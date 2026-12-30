// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.Story;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>Cached results of the heavier block probe around a player (refreshed every few seconds, not
/// every advisor tick). All fields describe the moment of the probe.</summary>
public sealed class VegaTipProbe
{
    /// <summary>Solid blocks in the column above the head (a cave roof reads high, a hut roof low).</summary>
    public int SolidAbove { get; set; }

    /// <summary>A torch / lantern / campfire / lava / fire within a few blocks — the spot is lit.</summary>
    public bool LightNear { get; set; }

    /// <summary>A placed torch or lantern within the probe box (the "drop a torch" tip stays quiet).</summary>
    public bool TorchNear { get; set; }

    /// <summary>Exposed (air-adjacent) ore blocks in the box, nearest first: block key + squared distance.</summary>
    public List<(string Key, int DistSq)> ExposedOres { get; } = new();

    /// <summary>Position of the nearest data cache / crystal in the box, or null.</summary>
    public Vector3i? DataCache { get; set; }
}

/// <summary>
/// VEGA context tips (#1077–#1082): situational advice that may REPEAT — rarely. Unlike the once-per-save
/// advisor hints (<see cref="ShipAiHintOnce"/>) every tip here has a dwell time (the situation must hold for a
/// few seconds), a per-tip cooldown, a hard repeat cap per save (after which VEGA considers it learned) and
/// a priority; all tips share one cadence per player (one line every couple of minutes at most, quiet right
/// after joining, banter counts against it too). Repeat counters persist as milestones without any schema
/// change: <c>vega:hint:&lt;id&gt;</c> for the first occurrence (exactly what the tips log already lists),
/// <c>vega:hint:&lt;id&gt;#2</c>, <c>#3</c>… afterwards and <c>#done</c> once the player reacted to a tip.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Minimum seconds between two context tips for one player (banter shares this cadence).</summary>
    private const double VegaTipGap = 120.0;

    /// <summary>No context tip in the first minute of a session — the join is busy enough.</summary>
    private const double VegaTipJoinQuiet = 60.0;

    /// <summary>A reaction this many seconds after a tip counts as "learned" and retires the tip for good.</summary>
    private const double VegaTipLearnWindow = 30.0;

    /// <summary>Seconds between the block probes around a player (the only non-trivial cost in here).</summary>
    private const double VegaTipProbeInterval = 10.0;

    /// <summary>Half-size of the block probe box (17³ loaded-chunk reads every probe).</summary>
    private const int VegaTipProbeRadius = 8;

    /// <summary>Column scan above the head; this many solid blocks up there = underground.</summary>
    private const int VegaTipColumnScan = 40;

    /// <summary>#3265: three light-stopping blocks overhead — the client's skylight turns a cell under that much rock dark
    /// (SkylightRules.CoverSolid), so VEGA's lamp and torch hints start where the dark does (a dug tunnel), not six blocks
    /// down. Leaves, plants, water and glass do not count (<see cref="CoversFromSky(BlockId, BlockDefinition)"/>): a tree's
    /// crown is no cave roof.</summary>
    internal const int VegaTipUndergroundSolid = 3;

    /// <summary>Ore rarity (per planet ore table) at or below which VEGA calls an ore "rare here".</summary>
    private const double VegaTipRareOreRarity = 0.03;

    /// <summary>On foot this far (m) from the landed ship, VEGA explains the compass's ship blip (#1594);
    /// walking back within <see cref="VegaTipShipNearDistance"/> counts as "learned".</summary>
    private const double VegaTipShipFarDistance = 150.0;
    private const double VegaTipShipNearDistance = 30.0;

    /// <summary>Within this many flight units of an unvisited wreck the "how to reach the wreck" tip stays quiet
    /// (#1882) — twice the approach reading's range, i.e. the pilot is already arriving.</summary>
    private const double VegaTipWreckQuietRange = SpaceWreckApproachRange * 2.0;

    /// <summary>The kind byte for a REPEATED context tip. The first occurrence of any tip goes out as a Kind-1
    /// advisor line (teaching moment, appended to the tips log); repeats use Kind 5 so the client can drop
    /// them when its speech queue is already busy. Both obey the VegaHints settings mute.</summary>
    private const byte VegaTipRepeatKind = 5;

    private enum VegaTipPriority { Safety = 0, Equipment = 1, Opportunity = 2 }

    private readonly record struct VegaTipSpec(
        string Id, VegaTipPriority Priority, double Dwell, double Cooldown, int MaxRepeats, bool AfterScanStage);

    /// <summary>Every context tip VEGA knows, in tie-break order (earlier wins on equal priority).</summary>
    private static readonly VegaTipSpec[] VegaTipTable =
    {
        // Vitals (#1082): the first occurrence is the old once-hint, later ones repeat with a long cooldown.
        new("o2",             VegaTipPriority.Safety,      0,  900, 4, false),
        new("energy",         VegaTipPriority.Safety,      0,  900, 4, false),
        new("hunger",         VegaTipPriority.Safety,      0,  900, 4, false),
        new("cold",           VegaTipPriority.Safety,      0,  900, 3, false),
        new("heat",           VegaTipPriority.Safety,      0,  900, 3, false),
        new("medkit",         VegaTipPriority.Safety,      3,  600, 3, false),
        new("hull_low",       VegaTipPriority.Safety,      3,  600, 3, false),
        // Equipment (#1078): "you have X but aren't using it".
        new("lamp_off",       VegaTipPriority.Equipment,   8,  600, 3, false),
        new("lamp_missing",   VegaTipPriority.Equipment,  10,  900, 2, false),
        new("torch_underground", VegaTipPriority.Equipment, 15, 900, 2, false),
        // #2257: a dark base and the Crystal Net researched, but nothing of the net built yet.
        new("crystal_night_light", VegaTipPriority.Opportunity, 10, 1800, 2, true),
        new("eat_now",        VegaTipPriority.Equipment,   5,  600, 3, false),
        // #4834: takes the place of "hunger" and "eat_now" where an empty stomach does no harm (Adventure).
        new("hunger_harmless", VegaTipPriority.Equipment,  0,  900, 1, false),
        new("wrong_tool",     VegaTipPriority.Equipment,   0,  600, 3, false),
        // #1686: a tool-tier gate turned a swing away. The reject toast already names the tool; VEGA adds the
        // WHY once, because the gate is the first wall a new player meets that no amount of persistence opens.
        new("tier_gate",      VegaTipPriority.Equipment,   0,  600, 3, false),
        new("scanner_idle",   VegaTipPriority.Equipment,   0,  900, 2, true),
        // #2139 ("Ressourcenscan"): digging a lot without ever having heard of the ore finder — scanner_idle only
        // spoke once you already carried one, so nothing ever pointed a new player to the blueprint.
        new("scanner_unknown", VegaTipPriority.Equipment,  0, 1800, 1, true),
        // #4829: after the first fights, while nothing in the pockets beats the starting weapons.
        new(BetterWeaponTip,  VegaTipPriority.Equipment,   5,  900, 1, false),
        new("speeder_far",    VegaTipPriority.Equipment,  10,  900, 2, true),
        // #1594: on foot and a long walk from the landed ship — tells a first-time player what the blue
        // compass blip is. Not gated on the scan stage (the player who needs it has not scanned anything yet).
        new("ship_far",       VegaTipPriority.Equipment,  30, 1800, 2, false),
        // Materials + progression (#1079).
        new("rare_ore_near",  VegaTipPriority.Opportunity, 3,  600, 3, true),
        new("needed_ore_near", VegaTipPriority.Opportunity, 3, 600, 3, true),
        new("data_cache_near", VegaTipPriority.Opportunity, 3, 900, 2, true),
        new("craftable_now",  VegaTipPriority.Opportunity, 0,  900, 3, true),
        new("blueprint_affordable", VegaTipPriority.Opportunity, 0, 900, 3, true),
        // Places + company (#1080).
        new("settlement_near", VegaTipPriority.Opportunity, 5, 900, 3, true),
        new("ruin_near",      VegaTipPriority.Opportunity, 5,  900, 3, true),
        new("factory_near",   VegaTipPriority.Opportunity, 5,  900, 3, true),
        new("treasure_near",  VegaTipPriority.Opportunity, 5,  900, 3, true),
        new("trader_near",    VegaTipPriority.Opportunity, 5,  900, 3, true),
        new("tameable_near",  VegaTipPriority.Opportunity, 5,  900, 3, true),
        // Story signal (#1109): an unread net fragment is somewhere on this world — VEGA gives a rough
        // bearing and marks it on the map, so the story is findable on purpose instead of by luck. As often as the
        // VEGA story has fragments (#4723).
        new("fragment_signal", VegaTipPriority.Opportunity, 5, 900, 6, true),
        new("player_near",    VegaTipPriority.Opportunity, 5,  900, 3, true),
        // Space (#1081).
        new("asteroid_near",  VegaTipPriority.Opportunity, 5,  900, 3, true),
        new("asteroid_no_tool", VegaTipPriority.Opportunity, 5, 900, 2, true),
        new("station_near",   VegaTipPriority.Opportunity, 5,  900, 2, true),
        // #1882: the system's derelict drifts on no planet, and pilots flew right under it — say how to get there:
        // the chart click + autopilot with an AI core Mk2 or better, else the radar's ▲/▼ height cue.
        new("wreck_signal",   VegaTipPriority.Opportunity, 5,  900, 2, true),
        new("wreck_signal_manual", VegaTipPriority.Opportunity, 5, 900, 2, true),
        // #2353: a debris field drifts in this system — chart click + waypoint, like the wreck.
        new("debris_signal",  VegaTipPriority.Opportunity, 5,  900, 2, true),
        // #2366: parked at the recorder of a field carved out — the thing left behind gets its name, once per save.
        new("debris_recorder", VegaTipPriority.Opportunity, 5, 900, 1, true),
        new("jump_ready",     VegaTipPriority.Opportunity, 0, 1800, 2, true),
    };

    private static readonly Dictionary<string, VegaTipSpec> VegaTips = VegaTipTable.ToDictionary(t => t.Id);

    /// <summary>Sort key for a cadence slot: priority first, then table order — so ties resolve the same
    /// way regardless of the order the conditions happen to be evaluated in.</summary>
    private static int VegaTipRank(VegaTipSpec s) => (int)s.Priority * 1000 + System.Array.IndexOf(VegaTipTable, s);

    /// <summary>Marker milestone: the player reacted to this tip — never again.</summary>
    private static string VegaTipDoneKey(string id) => "vega:hint:" + id + "#done";

    /// <summary>How often this tip has fired for the save (int.MaxValue once retired).</summary>
    private static int VegaTipCount(PlayerState p, string id)
    {
        if (p.Milestones.Contains(VegaTipDoneKey(id)))
        {
            return int.MaxValue;
        }

        string first = "vega:hint:" + id;
        string prefix = first + "#";
        int n = 0;
        foreach (var m in p.Milestones)
        {
            if (m == first || (m.StartsWith(prefix, System.StringComparison.Ordinal) && m.Length > prefix.Length))
            {
                n++;
            }
        }

        return n;
    }

    /// <summary>The player did the thing a recent tip suggested — retire that tip for this save.</summary>
    private void ShipAiTipLearned(PlayerSession session, string id)
    {
        if (session.Vega.VegaTipLastId != id || _uptime - session.Vega.VegaTipLastAt > VegaTipLearnWindow)
        {
            return;
        }

        if (session.State.Milestones.Add(VegaTipDoneKey(id)))
        {
            _repo.SavePlayer(session.State);
        }
    }

    /// <summary>Retires a tip for the save outright, with no reaction window — for a goal the server witnesses
    /// itself and that teaches the lesson on its own, like reaching a wreck (#1882).</summary>
    private void RetireVegaTip(PlayerSession session, string id)
    {
        if (session.State.Milestones.Add(VegaTipDoneKey(id)))
        {
            _repo.SavePlayer(session.State);
        }
    }

    /// <summary>Test seam: retire a tip as if the player had reacted right after it.</summary>
    public void VegaTipLearnedForTest(string playerId, string tipId)
    {
        if (FindSessionByPlayerId(playerId) is { } s)
        {
            s.Vega.VegaTipLastId = tipId;
            s.Vega.VegaTipLastAt = _uptime;
            ShipAiTipLearned(s, tipId);
        }
    }

    /// <summary>Test seam: forgets every context-tip cooldown and the cadence for a player — "enough time
    /// passed" without simulating a quarter hour of ticks (which would trip the silent-session sweep).</summary>
    public void SkipVegaTipCooldownsForTest(string playerId)
    {
        if (FindSessionByPlayerId(playerId) is { } s)
        {
            s.Vega.VegaTipCooldownUntil.Clear();
            s.Vega.VegaTipReadyAt = 0.0;
        }
    }

    /// <summary>Test seam: the tip ids whose conditions hold for a player right now (before dwell,
    /// cooldown, cap and cadence are applied) — plus the probe's view of the surroundings.</summary>
    public (IReadOnlyList<string> Candidates, int SolidAbove, bool LightNear, bool Aboard) VegaTipCandidatesForTest(string playerId)
    {
        if (FindSessionByPlayerId(playerId) is not { } s)
        {
            return (System.Array.Empty<string>(), 0, false, false);
        }

        var list = new List<(VegaTipSpec Spec, string Arg, string Mention)>();
        CollectVegaTipCandidates(s, list);
        return (list.Select(c => c.Spec.Id).ToList(), s.Vega.VegaProbe.SolidAbove, s.Vega.VegaProbe.LightNear, s.State.AboardShip);
    }

    /// <summary>Test seam: pacing state of one tip for a player (fired count, cooldown end, cadence end,
    /// dwell start or -1, server uptime).</summary>
    public (int Count, double CooldownUntil, double ReadyAt, double Since, double Uptime) VegaTipStateForTest(string playerId, string tipId)
    {
        if (FindSessionByPlayerId(playerId) is not { } s)
        {
            return (0, 0, 0, -1, _uptime);
        }

        return (VegaTipCount(s.State, tipId),
            s.Vega.VegaTipCooldownUntil.TryGetValue(tipId, out var cd) ? cd : 0,
            s.Vega.VegaTipReadyAt,
            s.Vega.VegaTipSince.TryGetValue(tipId, out var since) ? since : -1,
            _uptime);
    }

    /// <summary>Test seam: the suit-lamp state the server holds for a player.</summary>
    public bool LampOnForTest(string playerId) => FindSessionByPlayerId(playerId)?.LampOn ?? false;

    /// <summary>Test seam: sets the world clock (0..1 day fraction) so night-only tips can be exercised.</summary>
    public void SetDayFractionForTest(double fraction) => _dayFraction = fraction;

    /// <summary>Client → server: the suit lamp was toggled. Only the "you have a lamp but it is off" tip
    /// depends on it — an unknown state stays "off", which is also what a fresh client starts with.</summary>
    private void HandleSetLamp(PlayerSession session, SetLampIntent intent)
    {
        session.LampOn = intent.On;
        if (intent.On)
        {
            ShipAiTipLearned(session, "lamp_off");
        }

        RaiseGameEvent(session, GameEventKeys.LampToggled, intent.On ? "on" : "off"); // #2469: the tutorial's lamp lesson
    }

    // ---------------------------------------------------------------------------------------------
    // Event hooks feeding the tips.
    // ---------------------------------------------------------------------------------------------

    /// <summary>Every broken block: digging score, the by-hand streak and the rare-ore learned check.</summary>
    private void ShipAiOnBlockBroken(PlayerSession session, string blockKey)
    {
        var p = session.State;
        session.Vega.VegaMineRecent += 1.0;

        bool holdsDrill = _content.GetItem(HeldItemKey(p))?.Tool?.Kind == ToolKind.Drill;
        session.Vega.VegaHandMineStreak = holdsDrill ? 0 : session.Vega.VegaHandMineStreak + 1;

        if (blockKey.EndsWith("_ore", System.StringComparison.Ordinal))
        {
            ShipAiTipLearned(session, "rare_ore_near");
            ShipAiTipLearned(session, "needed_ore_near");
        }
    }

    /// <summary>The terrain scanner was used — the "you carry a scanner" nudge stays quiet for a while.</summary>
    private void ShipAiOnScannerUsed(PlayerSession session) => session.Vega.VegaScannerUsedAt = _uptime;

    // ---------------------------------------------------------------------------------------------
    // The 1 Hz evaluation (called from TickShipAi per session).
    // ---------------------------------------------------------------------------------------------

    private void TickVegaContextTips(PlayerSession session)
    {
        var p = session.State;
        session.Vega.VegaMineRecent *= 0.9;

        var candidates = new List<(VegaTipSpec Spec, string Arg, string Mention)>();
        CollectVegaTipCandidates(session, candidates);

        // #2469: a data cache in reach is the tutorial's "data fragments" moment — raised whatever the hints switch says
        // (a step line is no hint), and only while a step waits for it.
        if (HasGameEventListener(GameEventKeys.DataFound) && candidates.Any(c => c.Spec.Id == "data_cache_near"))
        {
            RaiseGameEvent(session, GameEventKeys.DataFound, "cache");
        }

        // Dwell bookkeeping: remember when each candidate first appeared; forget the ones that went away.
        var seen = new HashSet<string>();
        foreach (var c in candidates)
        {
            seen.Add(c.Spec.Id);
            if (!session.Vega.VegaTipSince.ContainsKey(c.Spec.Id))
            {
                session.Vega.VegaTipSince[c.Spec.Id] = _uptime;
            }
        }

        foreach (var id in session.Vega.VegaTipSince.Keys.ToList())
        {
            if (!seen.Contains(id))
            {
                session.Vega.VegaTipSince.Remove(id);
            }
        }

        session.Vega.VegaTipLive = seen; // #2479: the moment a deep dive is offered at (world:data_cache_near …), whatever the hints say

        // #2462 (B31): with the hints muted no tip goes out — each one counts its tellings in the save, so a tip sent to
        // a muted panel was spent unseen. The dwell bookkeeping above keeps running, so a tip whose situation still
        // holds speaks up once the hints are on again. A refused swing's tier-gate arming is dropped rather than kept
        // for later: that tip is only worth hearing at the wall.
        if (session.Vega.VegaHintsMuted)
        {
            session.Vega.VegaTierGateBlock = string.Empty;
            session.Vega.VegaTierGateTool = string.Empty;
            return;
        }

        bool gapOpen = _uptime >= session.Vega.VegaTipReadyAt; // cadence: has VEGA been quiet long enough?
        bool opportunityOpen = OpportunityTipsOpen(session);
        (VegaTipSpec Spec, string Arg, string Mention)? best = null;
        foreach (var c in candidates)
        {
            var s = c.Spec;
            if (s.AfterScanStage && !opportunityOpen)
            {
                continue; // opportunity tips wait until eating, mining and crafting are taught (#2469: the tutorial's gate)
            }

            if (HintHeldByTutorial(session, s.Id) && !(s.AfterScanStage && FollowsStory(session) && TutorialPackRunning(session)))
            {
                continue; // a tutorial step teaches this topic itself (#2469, G12: one teaching voice)
            }

            if (TutorialHoldsHint(session, s.Id))
            {
                // #2549: the basic training has not reached this topic yet (gates.holdHints) — nothing is spent. The tool-tier
                // arming is dropped like for a muted panel: that tip is only worth hearing at the wall, so the next refused
                // swing after the release arms it again.
                if (s.Id == "tier_gate")
                {
                    session.Vega.VegaTierGateBlock = string.Empty;
                    session.Vega.VegaTierGateTool = string.Empty;
                }

                continue;
            }

            if (_uptime - session.Vega.VegaTipSince[s.Id] < s.Dwell)
            {
                continue;
            }

            if (session.Vega.VegaTipCooldownUntil.TryGetValue(s.Id, out var until) && _uptime < until)
            {
                continue;
            }

            int count = VegaTipCount(p, s.Id);
            if (count >= s.MaxRepeats)
            {
                continue;
            }

            if (s.Priority != VegaTipPriority.Safety && RecentOfferTeaches(session, s.Id))
            {
                // #2459: the course VEGA offered a moment ago teaches this — the offer was its telling (the tool-tier tip is
                // armed by the very swing that made the workshop course due, and the offer pass runs before this one).
                BookHintAsTold(session, s.Id);
                session.Vega.VegaTipReadyAt = System.Math.Max(session.Vega.VegaTipReadyAt, _uptime + VegaTipGap);
                continue;
            }

            // The FIRST safety hint (low O2, freezing …) is the old teaching moment and never waits for
            // the cadence — everything else queues behind whatever VEGA said last.
            if (!gapOpen && !(s.Priority == VegaTipPriority.Safety && count == 0))
            {
                continue;
            }

            if (best is null || VegaTipRank(s) < VegaTipRank(best.Value.Spec))
            {
                best = c;
            }
        }

        if (best is { } pick)
        {
            if (pick.Spec.Priority != VegaTipPriority.Safety && OfferAbsorbsHint(session, pick.Spec.Id))
            {
                return; // #2459: a course that teaches this is due here — its offer speaks next second and books the tip as told
            }

            FireVegaTip(session, pick.Spec, pick.Arg, pick.Mention);
        }
    }

    private void FireVegaTip(PlayerSession session, VegaTipSpec spec, string arg, string mention)
    {
        var p = session.State;
        int count = VegaTipCount(p, spec.Id);
        p.Milestones.Add(count == 0 ? "vega:hint:" + spec.Id : "vega:hint:" + spec.Id + "#" + (count + 1));
        _repo.SavePlayer(p);

        session.Vega.VegaTipReadyAt = _uptime + VegaTipGap;
        session.Vega.VegaTipCooldownUntil[spec.Id] = _uptime + spec.Cooldown;
        session.Vega.VegaTipSince.Remove(spec.Id);
        session.Vega.VegaTipLastId = spec.Id;
        session.Vega.VegaTipLastAt = _uptime;
        if (mention.Length > 0)
        {
            session.Vega.VegaTipMentioned.Add(mention);
        }

        // #2560: the hunger tip with something edible in the pocket names it (its argument) and the key that eats it — the
        // same tip, pacing and count, in a variant line. The plain line (where food grows) stays for an empty pocket.
        // #4187: when that something is a drink, the line says "drink" instead of "eat".
        bool namesFood = spec.Id == "hunger" && arg.Length > 0;
        // #4574: the low-energy tip does the same with an energy cell in the pocket.
        string lineKey = spec.Id == "energy" && arg.Length > 0 ? "vega.hint.energy_cell"
            : spec.Id == BetterWeaponTip && arg.Length > 0 ? "vega.hint." + BetterWeaponBuildLine
            : !namesFood ? "vega.hint." + spec.Id
            : _content.GetItem(FirstEdibleItem(session) ?? string.Empty) is { Drink: true } ? "vega.hint.hunger_drink"
            : "vega.hint.hunger_food";
        SendVegaLine(session, lineKey, count == 0 ? (byte)1 : VegaTipRepeatKind, arg);
        if (namesFood)
        {
            session.Vega.VegaTipCooldownUntil["eat_now"] = _uptime + VegaTips["eat_now"].Cooldown; // it just said the same
        }

        // The tool-tier gate (#1686) is armed by a refused swing and disarmed once it has been explained —
        // the collector deliberately leaves it standing so a losing cadence slot does not swallow the tip.
        if (spec.Id == "tier_gate")
        {
            session.Vega.VegaTierGateBlock = string.Empty;
            session.Vega.VegaTierGateTool = string.Empty;
        }

        // The fragment signal (#1109) also marks the spoken-of fragment on everyone's map — the mention
        // carries its key ("frag:<key>"), and the POI drops off on its own once the fragment is picked up.
        if (spec.Id == "fragment_signal" && mention.StartsWith("frag:", System.StringComparison.Ordinal)
            && !_meta.RevealedPois.Contains(_world.LocationId + "|" + mention))
        {
            RevealPoi(_world.LocationId + "|" + mention);
        }
    }

    // ---------------------------------------------------------------------------------------------
    // Conditions.
    // ---------------------------------------------------------------------------------------------

    private void CollectVegaTipCandidates(PlayerSession session, List<(VegaTipSpec, string, string)> outList)
    {
        if (IsAirborne(session))
        {
            return; // every tip is about somebody on the ground, in a station or in space
        }

        var p = session.State;
        void Add(string id, string arg = "", string mention = "")
        {
            if (mention.Length > 0 && session.Vega.VegaTipMentioned.Contains(mention))
            {
                return;
            }

            outList.Add((VegaTips[id], arg, mention));
        }

        bool inSpace = InSpace(p.PlayerId);
        bool docked = InStation(p.PlayerId);
        bool onFoot = !p.AboardShip && !p.InEva && !inSpace && !docked && p.InSpeeder.Length == 0
                      && !ShipInteriorContains(p.Position);
        bool onSurface = !p.AboardShip && !inSpace && !docked; // on foot OR driving

        // #1686: the player just hit a tool-tier gate — anywhere, because asteroid ore gates the same way.
        // The arming SURVIVES this call: candidates are collected every tick but at most one tip fires per
        // cadence slot, so clearing here would drop the tip whenever a safety hint outranked it. FireVegaTip
        // clears it once the line actually goes out; the mention key keeps a player hammering the same wall
        // to one telling rather than one per swing.
        if (session.Vega.VegaTierGateBlock.Length > 0)
        {
            Add("tier_gate", session.Vega.VegaTierGateBlock + VegaArgSeparator + session.Vega.VegaTierGateTool,
                "tier:" + session.Vega.VegaTierGateBlock);
        }

        // --- Vitals (#1082) ---
        if (p.Oxygen < 25f)
        {
            Add("o2");
        }

        if (p.SuitEnergy < 15f)
        {
            Add("energy", EnergyCellName(session)); // #4574: a carried cell is named in the line (empty = none)
        }

        if (p.Hunger < 40f && Rules.HungerHurts)
        {
            Add("hunger", EdibleFoodName(session)); // #2560: carried food is named in the line (empty = none)
        }

        if (p.SuitClimateActive)
        {
            Add(session.Hazards.EffectiveTemperatureC < ComfortLowC ? "cold" : "heat");
        }

        if (p.Health < 40f && p.Health > 0f && HasHealingItem(p))
        {
            Add("medkit");
        }

        // --- Equipment (#1078) ---
        if (BetterWeaponTipFits(session))
        {
            Add(BetterWeaponTip, KnownBetterWeaponName(session)); // a known blueprint is named in the line (empty = none)
        }

        if (p.Hunger < 40f && !Rules.HungerHurts)
        {
            Add("hunger_harmless");
        }
        else if (p.Hunger < 40f && HasFoodItem(p))
        {
            Add("eat_now");
        }

        if (onFoot)
        {
            RefreshVegaProbe(session);
            var probe = session.Vega.VegaProbe;
            bool night = LocalDayFraction(session.State.Position) is < 0.15 or > 0.85; // #1865: the local sun
            bool underground = probe.SolidAbove >= VegaTipUndergroundSolid;
            bool dark = (night || underground) && !probe.LightNear;
            bool hasLamp = WearsLamp(p); // #2110: the lamp lights only while worn (#3339: the Ressaw lamp is one too)
            if (dark && hasLamp && !session.LampOn)
            {
                Add("lamp_off");
            }
            else if (dark && !hasLamp && RecipeKnownFor(p, "suit_lamp"))
            {
                Add("lamp_missing");
            }

            if (underground && p.Inventory.Has("torch", 1) && !probe.TorchNear)
            {
                Add("torch_underground");
            }

            if (night && p.UnlockedBlueprints.Contains(CrystalFirstBlueprint) && InOwnBaseZone(p.PlayerId, p.Position.ToBlock())
                && !CrystalNet.Cells.Values.Any(c => c.OwnerId == p.PlayerId && !c.IsConduit))
            {
                Add("crystal_night_light"); // #2257: "how about a night light for your base?" — gone once anything of the net stands
            }

            if (session.Vega.VegaHandMineStreak >= 8 && CarriesTool(p, ToolKind.Drill))
            {
                Add("wrong_tool");
            }

            if (session.Vega.VegaMineRecent > 4.0 && p.Inventory.Has("terrain_scanner", 1)
                && (session.Vega.VegaScannerUsedAt <= 0.0 || _uptime - session.Vega.VegaScannerUsedAt > 300.0))
            {
                Add("scanner_idle");
            }

            if (session.Vega.VegaMineRecent > 4.0 && !p.Inventory.Has("terrain_scanner", 1)
                && !p.UnlockedBlueprints.Contains("terrain_scanner"))
            {
                Add("scanner_unknown");
            }

            // --- Materials (#1079) ---
            if (probe.ExposedOres.Count > 0)
            {
                var ores = _world.Planet?.Ores;
                foreach (var (key, _) in probe.ExposedOres)
                {
                    var vein = ores?.FirstOrDefault(o => o.Block == key);
                    if (vein is not null && vein.Rarity <= VegaTipRareOreRarity && !session.Vega.VegaTipMentioned.Contains("ore:" + key))
                    {
                        Add("rare_ore_near", ItemDisplayName(session, key), "ore:" + key);
                        break;
                    }
                }

                foreach (var (key, _) in probe.ExposedOres)
                {
                    if (session.Vega.VegaTipMentioned.Contains("need:" + key))
                    {
                        continue;
                    }

                    if (MissingOreFor(p, key) is { } target)
                    {
                        Add("needed_ore_near", ItemDisplayName(session, key) + VegaArgSeparator + target, "need:" + key);
                        break;
                    }
                }
            }

            if (probe.DataCache is { } cache)
            {
                Add("data_cache_near", "", "cache:" + cache.X + "," + cache.Y + "," + cache.Z);
            }
        }

        if (onSurface && p.InSpeeder.Length == 0)
        {
            foreach (var sp in p.DeployedSpeeders)
            {
                if (sp.HomeBodyId == _world.LocationId
                    && WrapDistSq(p.Position, new Vector3f(sp.X, sp.Y, sp.Z)) > 150.0 * 150.0)
                {
                    Add("speeder_far");
                    break;
                }
            }
        }

        // --- Far from the landed ship (#1594) — the same shape as speeder_far, against the ship's heal tank ---
        if (onFoot)
        {
            var landed = _worlds.Active.LandedFor(p.PlayerId);
            if (landed.Placed)
            {
                double shipDistSq = WrapDistSq(p.Position, landed.HealTank);
                if (shipDistSq > VegaTipShipFarDistance * VegaTipShipFarDistance)
                {
                    Add("ship_far");
                }
                else if (shipDistSq < VegaTipShipNearDistance * VegaTipShipNearDistance)
                {
                    ShipAiTipLearned(session, "ship_far"); // walked back after the tip → never again
                }
            }
        }

        // --- Progression (#1079) — a recipe/blueprint sweep, so only when a tip could actually go out ---
        if (_uptime >= session.Vega.VegaTipReadyAt && OpportunityTipsOpen(session))
        {
            if (CraftableNow(session) is { } recipe)
            {
                Add("craftable_now", recipe.Name, "craft:" + recipe.Key);
            }

            if (AffordableBlueprint(session) is { } bp)
            {
                Add("blueprint_affordable", bp.Name, "bp:" + bp.Key);
            }
        }

        // --- Places + company (#1080) ---
        if (onSurface)
        {
            CollectPlaceTips(session, Add);
        }

        // --- Space (#1081) ---
        if (session.Ships.TryGetValue(session.ActiveShipId, out var ship))
        {
            if ((p.AboardShip || inSpace) && ship.HasModule("jump_generator") && p.KnownSystems.Count <= 1)
            {
                Add("jump_ready");
            }

            if (inSpace)
            {
                CollectSpaceTips(session, ship, Add);
            }
        }
    }

    private void CollectPlaceTips(PlayerSession session, System.Action<string, string, string> add)
    {
        var p = session.State;
        const double near2 = 120.0 * 120.0;
        var flat = new Vector3f(p.Position.X, 0f, p.Position.Z);

        foreach (var s in _settlements)
        {
            var centre = new Vector3f((s.Min.X + s.Max.X) * 0.5f, 0f, (s.Min.Z + s.Max.Z) * 0.5f);
            if (WrapDistSq(flat, centre) > near2)
            {
                continue;
            }

            bool inside = p.Position.X >= s.Min.X - 8 && p.Position.X <= s.Max.X + 8
                          && p.Position.Z >= s.Min.Z - 8 && p.Position.Z <= s.Max.Z + 8;
            if (inside)
            {
                if (!s.Ruined)
                {
                    ShipAiTipLearned(session, "settlement_near");
                }

                continue;
            }

            add(s.Ruined ? "ruin_near" : "settlement_near", SettlementNameFor(s, session.Locale), (s.Ruined ? "ruin:" : "settlement:") + s.Name); // #3983: a metropolis's name in the player's language
        }

        for (int i = 0; i < _vaultEntrances.Count; i++)
        {
            var v = _vaultEntrances[i];
            if (WrapDistSq(flat, new Vector3f(v.X, 0f, v.Z)) <= near2)
            {
                add("ruin_near", string.Format(Localize(session.Locale, "poi.ruin"), (char)('A' + i)), "vault:" + i);
            }
        }

        for (int i = 0; i < _railRuins.Count; i++)
        {
            var c = _railRuins[i].Centre;
            if (WrapDistSq(flat, new Vector3f(c.X, 0f, c.Z)) <= near2)
            {
                add("ruin_near", Localize(session.Locale, "poi.rail_ruin"), "rail_ruin:" + i); // #2166
            }
        }

        foreach (var f in _factories)
        {
            if (WrapDistSq(flat, new Vector3f(f.TerminalPos.X, 0f, f.TerminalPos.Z)) <= near2)
            {
                add("factory_near", f.Name, "factory:" + f.Id);
            }
        }

        foreach (var cont in _containers)
        {
            if (cont.Id.StartsWith(ChestContainerIdPrefix, System.StringComparison.Ordinal)
                && _meta.RevealedPois.Contains(ChestRevealKey(cont))
                && WrapDistSq(p.Position, cont.Position) <= 80.0 * 80.0)
            {
                add("treasure_near", "", "chest:" + cont.Id);
            }
        }

        // A VEGA tip (#2470, synthesis §4.5 "VEGA-Tipps hängen am VEGA-Start"): only once the player's story track has
        // started — a newcomer in the basic training is not pointed at story finds (a fragment they pick up still reads).
        if (StoryActive && StoryTrackStarted(session) && NearestUnreadFragment(_worlds.Active, p.Position) is { } nearest)
        {
            add(FragmentSignalTip, WayTo(session, p.Position, nearest.Pos, _world.Circumference), "frag:" + nearest.Key);
        }

        // Only a trader whose pilot stands here: one on its approach (#2603) or not yet stood down has no position.
        if (TouchedDownTraderHere() is { PilotNpcId: not 0 } lt && WrapDistSq(p.Position, lt.PilotPos) <= 60.0 * 60.0)
        {
            add("trader_near", "", "trader:" + lt.Id);
        }

        if (p.Inventory.Has("creature_translator", 1))
        {
            foreach (var c in _creatures)
            {
                if (c.Kind != CombatEntityKind.Creature || c.Hostile || c.IsCompanion || c.SpeciesId.Length == 0
                    || p.TamedSpecies.Contains(_world.LocationId + ":" + c.SpeciesId)
                    || WrapDistSq(p.Position, c.Position) > 30.0 * 30.0)
                {
                    continue;
                }

                add("tameable_near", "", "tame:" + c.SpeciesId);
                break;
            }
        }

        foreach (var other in JoinedInActiveWorld())
        {
            // An invisible fleet-admin observer is never "a pilot nearby" (#2460, N2) — naming them would out them.
            if (ReferenceEquals(other, session) || other.Spectating || HiddenFrom(session, other) || other.State.AboardShip || OffGround(other)
                || WrapDistSq(p.Position, other.State.Position) > 60.0 * 60.0)
            {
                continue;
            }

            add("player_near", other.State.Name, "player:" + other.State.PlayerId);
            break;
        }
    }

    private void CollectSpaceTips(PlayerSession session, ShipState ship, System.Action<string, string, string> add)
    {
        var p = session.State;
        if (!_playerInstance.TryGetValue(p.PlayerId, out var instanceId) || !_spaceInstances.TryGetValue(instanceId, out var instance))
        {
            return;
        }

        var pos = instance.PlayerPoses.TryGetValue(p.PlayerId, out var pose) ? pose.Pos : instance.ShipPosition;
        bool asteroidNear = false, stationNear = false;
        CombatEntity? wreck = null;
        CombatEntity? field = null;
        CombatEntity? recorder = null;
        foreach (var e in instance.Entities)
        {
            if (e.Kind == CombatEntityKind.Asteroid && !asteroidNear && DistSq(pos, e.Position) <= 80.0 * 80.0)
            {
                asteroidNear = true;
            }
            else if (e.Kind == CombatEntityKind.SpaceStation && !stationNear && !IsDerelictId(e.Id) // #2632: a derelict has its own line
                     && DistSq(pos, e.Position) <= 150.0 * 150.0)
            {
                stationNear = true;
            }
            else if (e.Kind == CombatEntityKind.Wreck && wreck is null && !p.Scanned.Contains(SpaceWreckScanPrefix + e.Id)
                     && DistSq(pos, e.Position) > VegaTipWreckQuietRange * VegaTipWreckQuietRange)
            {
                wreck = e; // not visited yet, and not already right in front of the nose
            }
            else if (e.Kind == CombatEntityKind.DebrisField && field is null && !p.Scanned.Contains(DebrisFieldScanKey(e.Id))
                     && DistSq(pos, e.Position) > VegaTipWreckQuietRange * VegaTipWreckQuietRange)
            {
                field = e; // #2353: an unread debris field somewhere out there
            }
            else if (e.Kind == CombatEntityKind.DebrisField && recorder is null && p.Scanned.Contains(DebrisFieldScanKey(e.Id))
                     && InsideDebrisField(e, pos) && !DebrisFieldHasSalvageLeft(instance, e.Id))
            {
                recorder = e; // #2366: inside a field read and carved out — only its recorder is left to wonder about
            }
        }

        if (wreck is not null)
        {
            // #1882: the autopilot (AI core Mk2+) flies the pitch too once the wreck is the chart waypoint; without
            // it the pilot has to read the radar's height cue.
            add(VegaCoreTier(session) >= 2 ? "wreck_signal" : "wreck_signal_manual", wreck.Name, "wreck:" + wreck.Id);
        }

        if (field is not null)
        {
            add("debris_signal", field.Name, "debris:" + field.Id);
        }

        if (recorder is not null)
        {
            add("debris_recorder", "", "recorder:" + recorder.Id);
        }

        if (asteroidNear)
        {
            add(ShipCanMineAsteroids(ship) ? "asteroid_near" : "asteroid_no_tool", "", "asteroids:" + instanceId);
        }

        if (stationNear && (TutorialGate(session, StoryGateNames.StationNear) ?? true)) // #2469: while the docking step is open
        {
            add("station_near", "", "station:" + instanceId);
        }

        float max = ShipHullMaxFor(ship);
        if (max > 0f && ship.Hull > 0f && ship.Hull / max < 0.4f)
        {
            add("hull_low", "", "");
        }
    }

    private static double DistSq(Vector3f a, Vector3f b)
    {
        double dx = a.X - b.X, dy = a.Y - b.Y, dz = a.Z - b.Z;
        return dx * dx + dy * dy + dz * dz;
    }

    /// <summary>Any built module that can break asteroids (a mining tool or a dual laser — weapon_class 0 / 2).</summary>
    private bool ShipCanMineAsteroids(ShipState ship)
    {
        foreach (var key in ship.Modules)
        {
            if (_content.GetShipModule(key) is { } def && def.Stats.ContainsKey("weapon_damage"))
            {
                int cls = (int)def.Stats.GetValueOrDefault("weapon_class", 1);
                if (cls == 0 || cls == 2)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Hull maximum of a ship from its design + modules — the same sum <see cref="RecomputeShipCombatStats"/>
    /// applies to the cursor ship, usable for any session's ship without touching the cursor.</summary>
    private float ShipHullMaxFor(ShipState ship)
    {
        var design = _content.GetShip(ship.ShipType);
        float hull = ship.IsCustom ? CustomShipStatsFor(ship).HullMax : design?.BaseHull ?? BaseHull;
        foreach (var key in ship.Modules)
        {
            if (_content.GetShipModule(key) is { } m)
            {
                hull += (float)m.Stats.GetValueOrDefault("hull", 0);
            }
        }

        return hull;
    }

    // ---------------------------------------------------------------------------------------------
    // Inventory / content helpers.
    // ---------------------------------------------------------------------------------------------

    /// <summary>Separator between several <c>{n}</c> arguments packed into one <c>ShipAiLine.LineArg</c>.</summary>
    private const string VegaArgSeparator = "\u001f";

    private bool HasFoodItem(PlayerState p)
    {
        foreach (var slot in p.Inventory.Slots)
        {
            if (slot is not null && _content.GetItem(slot.Item)?.ConsumeHunger > 0f)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>#2560: the localized name of something the player can eat right now — a consumable (what the held item's
    /// right-click eats) that fills the stomach without hurting (toxic berries fill a little too, but VEGA does not
    /// recommend them), the quick-bar first (slots 0..8 lead the personal inventory) — or empty when the pockets hold
    /// nothing edible.</summary>
    private string EdibleFoodName(PlayerSession session)
        => FirstEdibleItem(session) is { } item ? ItemDisplayName(session, item) : string.Empty;

    /// <summary>The first thing in the pockets the player can eat or drink right now (see <see cref="EdibleFoodName"/>),
    /// or null.</summary>
    private string? FirstEdibleItem(PlayerSession session)
    {
        foreach (var slot in session.State.Inventory.Slots)
        {
            if (slot is not null
                && _content.GetItem(slot.Item) is { Category: ItemCategory.Consumable, ConsumeHunger: > 0f, ConsumeHealth: >= 0f })
            {
                return slot.Item;
            }
        }

        return null;
    }

    private bool HasHealingItem(PlayerState p)
    {
        if (p.Inventory.Has("field_medkit", 1))
        {
            return true;
        }

        foreach (var slot in p.Inventory.Slots)
        {
            if (slot is not null && _content.GetItem(slot.Item)?.ConsumeHealth > 0f)
            {
                return true;
            }
        }

        return false;
    }

    private bool CarriesTool(PlayerState p, ToolKind kind)
    {
        foreach (var slot in p.Inventory.Slots)
        {
            if (slot is not null && _content.GetItem(slot.Item)?.Tool?.Kind == kind)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>A recipe producing <paramref name="itemKey"/> whose blueprint (if any) the player has.</summary>
    private bool RecipeKnownFor(PlayerState p, string itemKey)
    {
        foreach (var r in _content.Recipes.Values)
        {
            if (r.Outputs.Any(o => o.Item == itemKey)
                && (string.IsNullOrEmpty(r.RequiredBlueprint) || p.UnlockedBlueprints.Contains(r.RequiredBlueprint)))
            {
                return true;
            }
        }

        return false;
    }

    private string ItemDisplayName(PlayerSession session, string key)
        => LocalizedName(session.Locale, _content.GetItem(key)?.NameKey ?? _content.GetBlock(key)?.NameKey, key);

    /// <summary>
    /// Remembers that a tool-tier gate just refused a swing (#1686) so VEGA can explain it on the next cadence
    /// slot. Only armed when the content set actually HAS a tool that opens the gate — "you need something
    /// better" is worthless advice when nothing better exists. #2525: and only for a real tier gate — the right kind
    /// of tool in hand, too weak. Stone swung at with a block or an empty hand is no gate: the tip ("too hard for your
    /// drill") and the tutorial's tier-gate moment would talk nonsense there.
    /// </summary>
    private void NoteTierGate(PlayerSession session, BlockDefinition block)
    {
        if (!MiningRules.IsTierGate(ActiveTool(session.State), block)
            || MiningRules.CheapestToolFor(_content, block) is not { } wanted)
        {
            return;
        }

        session.Vega.VegaTierGateBlock = LocalizedName(session.Locale, block.NameKey, block.Key);
        session.Vega.VegaTierGateTool = LocalizedName(session.Locale, wanted.NameKey, wanted.Key);
        session.Tutorial.TierGateRefusedAt = _uptime; // #2480: the "Workshop and titanium" course's moment (world:tier_gate)
        RaiseGameEvent(session, GameEventKeys.MineRefused, block.Key); // #2469: the tutorial's tool-tier reaction (it absorbs the tip's first telling)
    }

    /// <summary>#2469: whether the opportunity and progression tips may speak — the tutorial pack's <c>opportunityTips</c>
    /// gate (synthesis §5.3: eating, mining and crafting taught or skipped, or the tutorial off — today's moment), open when
    /// no tutorial pack has a say — and for a player who follows the story whatever the training says (#4727).</summary>
    private bool OpportunityTipsOpen(PlayerSession session)
        => FollowsStory(session) || (TutorialGate(session, StoryGateNames.OpportunityTips) ?? true);

    /// <summary>The name of something the player could make or unlock if only they had more of this ore:
    /// a known recipe using it directly (player short of the amount) or an unlockable blueprint whose
    /// unlock cost lists it. Null when the ore is not on any shopping list.</summary>
    private string? MissingOreFor(PlayerState p, string oreKey)
    {
        int have = p.Inventory.CountOf(oreKey);
        foreach (var r in _content.Recipes.Values)
        {
            if (!string.IsNullOrEmpty(r.RequiredBlueprint) && !p.UnlockedBlueprints.Contains(r.RequiredBlueprint))
            {
                continue;
            }

            foreach (var input in r.Inputs)
            {
                if (input.Item == oreKey && have < input.Count && r.Outputs.Count > 0)
                {
                    return ItemDisplayNameFor(p, r.Outputs[0].Item);
                }
            }
        }

        foreach (var bp in _content.Blueprints.Values)
        {
            if (p.UnlockedBlueprints.Contains(bp.Key) || bp.Prerequisites.Any(pr => !p.UnlockedBlueprints.Contains(pr)) || BlueprintHiddenFor(p, bp)) // #3350
            {
                continue;
            }

            foreach (var cost in bp.UnlockCost)
            {
                if (cost.Item == oreKey && have < cost.Count)
                {
                    return LocalizedName(SessionLocaleOf(p), bp.NameKey, bp.Key);
                }
            }
        }

        return null;
    }

    private string SessionLocaleOf(PlayerState p) => FindSessionByPlayerId(p.PlayerId)?.Locale ?? "en";

    private string ItemDisplayNameFor(PlayerState p, string key)
        => LocalizedName(SessionLocaleOf(p), _content.GetItem(key)?.NameKey ?? _content.GetBlock(key)?.NameKey, key);

    /// <summary>A recipe the player can craft right now (blueprint known, every input in the inventory) whose
    /// output they do not own yet and that VEGA has not mentioned this session.</summary>
    private (string Key, string Name)? CraftableNow(PlayerSession session)
    {
        var p = session.State;
        foreach (var r in _content.Recipes.Values)
        {
            if (r.Inputs.Count == 0 || r.Outputs.Count == 0 || session.Vega.VegaTipMentioned.Contains("craft:" + r.Key))
            {
                continue;
            }

            if (!string.IsNullOrEmpty(r.RequiredBlueprint) && !p.UnlockedBlueprints.Contains(r.RequiredBlueprint))
            {
                continue;
            }

            if (p.Inventory.CountOf(r.Outputs[0].Item) > 0)
            {
                continue; // they made (or found) one already — no need to point at the recipe
            }

            bool all = true;
            foreach (var input in r.Inputs)
            {
                if (BackpackCountOf(p, input) < input.Count)
                {
                    all = false;
                    break;
                }
            }

            if (all)
            {
                return (r.Key, ItemDisplayName(session, r.Outputs[0].Item));
            }
        }

        return null;
    }

    /// <summary>An ingredient in the backpack, a group ingredient's other members included (#2958: pale logs are wood).</summary>
    private int BackpackCountOf(PlayerState p, ItemAmount need)
    {
        int n = p.Inventory.CountOf(need.Item);
        foreach (var member in _content.GroupMembersOf(need))
        {
            if (member != need.Item)
            {
                n += p.Inventory.CountOf(member);
            }
        }

        return n;
    }

    /// <summary>A locked blueprint whose prerequisites are met and whose knowledge + item cost the player
    /// can pay right now, not yet mentioned this session — the most useful one first (<see cref="BlueprintTipRank"/>,
    /// #4829), the data order among equals.</summary>
    private (string Key, string Name)? AffordableBlueprint(PlayerSession session)
    {
        var p = session.State;
        BlueprintDefinition? best = null;
        int bestRank = int.MaxValue;
        foreach (var bp in _content.Blueprints.Values)
        {
            if (p.UnlockedBlueprints.Contains(bp.Key) || session.Vega.VegaTipMentioned.Contains("bp:" + bp.Key) || BlueprintHiddenFor(session, bp) // #3350
                || bp.KnowledgeCost > p.KnowledgePoints
                || bp.Prerequisites.Any(pr => !p.UnlockedBlueprints.Contains(pr)))
            {
                continue;
            }

            bool all = true;
            foreach (var cost in bp.UnlockCost)
            {
                if (BackpackCountOf(p, cost) < cost.Count)
                {
                    all = false;
                    break;
                }
            }

            if (all && BlueprintTipRank(session, bp) is var rank && rank < bestRank)
            {
                best = bp;
                bestRank = rank;
            }
        }

        return best is null ? null : (best.Key, LocalizedName(session.Locale, best.NameKey, best.Key));
    }

    // ---------------------------------------------------------------------------------------------
    // The block probe.
    // ---------------------------------------------------------------------------------------------

    private void RefreshVegaProbe(PlayerSession session)
    {
        if (_uptime < session.Vega.VegaTipProbeAt)
        {
            return;
        }

        session.Vega.VegaTipProbeAt = _uptime + VegaTipProbeInterval;
        var probe = session.Vega.VegaProbe;
        probe.ExposedOres.Clear();
        probe.DataCache = null;
        probe.LightNear = false;
        probe.TorchNear = false;

        var p = session.State.Position;
        var centre = WorldConstants.CanonicalBlock(new Vector3i(
            (int)System.Math.Floor(p.X), (int)System.Math.Floor(p.Y + 1f), (int)System.Math.Floor(p.Z)), _world.Circumference);

        // Column above the head — a real cave roof or a dug tunnel's cap is several blocks thick, a hut roof or canopy is not.
        int solid = 0;
        for (int y = 2; y <= VegaTipColumnScan; y++)
        {
            if (CoversFromSky(_world.GetBlockIfLoaded(new Vector3i(centre.X, centre.Y + y, centre.Z))))
            {
                solid++;
            }
        }

        probe.SolidAbove = solid;

        int r = VegaTipProbeRadius;
        int nearestCache = int.MaxValue;
        for (int dx = -r; dx <= r; dx++)
            for (int dy = -r; dy <= r; dy++)
                for (int dz = -r; dz <= r; dz++)
                {
                    var cell = WorldConstants.CanonicalBlock(new Vector3i(centre.X + dx, centre.Y + dy, centre.Z + dz), _world.Circumference);
                    var b = _world.GetBlockIfLoaded(cell);
                    if (b.IsAir)
                    {
                        continue;
                    }

                    string? key = _world.Definition(b)?.Key;
                    if (key is null)
                    {
                        continue;
                    }

                    int distSq = dx * dx + dy * dy + dz * dz;
                    switch (key)
                    {
                        case "torch":
                        case "lantern":
                            probe.TorchNear = true;
                            if (distSq <= 36) { probe.LightNear = true; }
                            break;
                        case "campfire":
                        case "fire":
                        case "lava":
                        case "glowstone":
                            if (distSq <= 36) { probe.LightNear = true; }
                            break;
                        case "data_cache":
                        case "crystal":
                            if (distSq < nearestCache)
                            {
                                nearestCache = distSq;
                                probe.DataCache = cell;
                            }
                            break;
                        default:
                            if (key.EndsWith("_ore", System.StringComparison.Ordinal) && IsExposed(cell))
                            {
                                probe.ExposedOres.Add((key, distSq));
                            }
                            break;
                    }
                }

        probe.ExposedOres.Sort((a, b2) => a.DistSq.CompareTo(b2.DistSq));
    }

    /// <summary>A block overhead counts toward "underground" (<see cref="CoversFromSky(BlockId, BlockDefinition)"/>).</summary>
    private bool CoversFromSky(BlockId id) => CoversFromSky(id, id.IsAir ? null : _world.Definition(id));

    /// <summary>#3265: whether a block overhead keeps the daylight out, like the client's skylight rule (the block-light
    /// flood's): air, the see-through blocks (water, the gas sea, glass, fields, fire), plants and a tree's leaves let it
    /// through, so standing under a crown or a glass roof is not "underground". An unknown id counts as rock.</summary>
    internal static bool CoversFromSky(BlockId id, BlockDefinition? def)
    {
        if (id.IsAir)
        {
            return false;
        }

        if (def is null)
        {
            return true;
        }

        return def.Category != "flora" && !TreeFoliage.IsKey(def.Key)
               && def.Key is not ("water" or "gas" or "gas_dense" or "fire" or "glass" or "glass_clear" or "force_field"
                   or "force_field_off" or "energy_gate" or "phase_block_open");
    }

    /// <summary>An ore the player can actually see: at least one of its six neighbours is air.</summary>
    private bool IsExposed(Vector3i cell)
        => _world.GetBlockIfLoaded(new Vector3i(cell.X + 1, cell.Y, cell.Z)).IsAir
           || _world.GetBlockIfLoaded(new Vector3i(cell.X - 1, cell.Y, cell.Z)).IsAir
           || _world.GetBlockIfLoaded(new Vector3i(cell.X, cell.Y + 1, cell.Z)).IsAir
           || _world.GetBlockIfLoaded(new Vector3i(cell.X, cell.Y - 1, cell.Z)).IsAir
           || _world.GetBlockIfLoaded(new Vector3i(cell.X, cell.Y, cell.Z + 1)).IsAir
           || _world.GetBlockIfLoaded(new Vector3i(cell.X, cell.Y, cell.Z - 1)).IsAir;

    /// <summary>Test seam: forces the next advisor poll to re-probe the blocks around a player.</summary>
    public void ResetVegaProbeForTest(string playerId)
    {
        if (FindSessionByPlayerId(playerId) is { } s)
        {
            s.Vega.VegaTipProbeAt = 0.0;
        }
    }
}
