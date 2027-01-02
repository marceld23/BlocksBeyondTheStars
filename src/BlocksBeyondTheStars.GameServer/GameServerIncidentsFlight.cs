// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The random mini events in flight (#4152): <c>ship_fault</c> (the drive fails, #4155), <c>lost_cargo</c> (a trader's
/// cargo drifts, #4156), <c>trader_breakdown</c> (a trader out of power, #4157) and <c>stowaway</c> (a young animal in the
/// cargo hold, #4158 — in <c>GameServerIncidentsFlight.Stowaway.cs</c>). Nothing here damages, hurries or takes anything
/// from the player except a hand-over they fly up to make, all at once.
/// </summary>
public sealed partial class GameServer
{
    internal const string ShipFaultKey = "ship_fault";
    internal const string LostCargoKey = "lost_cargo";
    internal const string TraderBreakdownKey = "trader_breakdown";

    /// <summary>The minigame that restarts the drive (registered in <c>data/minigames/catalog.json</c>).</summary>
    internal const string StartSequenceGame = "start_sequence";

    /// <summary>The refusal of a hyperjump, a body jump or a wormhole passage while the drive is down.</summary>
    internal const string ShipFaultNoJumpReason = "@srv.incident.fault_no_jump";

    internal const string ShipFaultStartLine = "incident.ship_fault.start";
    internal const string ShipFaultChip = "incident.ship_fault.chip";
    internal const string ShipFaultRemindLine = "incident.ship_fault.remind";
    internal const string ShipFaultRestartLabel = "incident.ship_fault.c_restart";
    internal const string ShipFaultDoneLine = "incident.ship_fault.done";
    internal const string ShipFaultDoneSkipLine = "incident.ship_fault.done_skip";
    internal const string ShipFaultUnlockedLine = "incident.ship_fault.unlocked";

    /// <summary>The choice word of the reminder's button (opens the Start Sequence again).</summary>
    internal const string ShipFaultRestartChoice = "restart";

    internal const string LostCargoStartLine = "incident.lost_cargo.start";
    internal const string LostCargoChip = "incident.lost_cargo.chip";
    internal const string LostCargoThanksLine = "incident.lost_cargo.thanks";
    internal const string LostCargoMissingLine = "incident.lost_cargo.missing";

    internal const string TraderBreakdownStartLine = "incident.trader_breakdown.start";
    internal const string TraderBreakdownChip = "incident.trader_breakdown.chip";
    internal const string TraderBreakdownThanksLine = "incident.trader_breakdown.thanks";
    internal const string TraderBreakdownMissingLine = "incident.trader_breakdown.missing";

    /// <summary>VEGA reminds a pilot whose drive is still down this often (seconds).</summary>
    internal const double ShipFaultRemindSeconds = 40.0;

    /// <summary>A mini event's trader appears this far from the lead pilot (units, uniform between) …</summary>
    internal const float IncidentTraderMinDistance = 90f;

    internal const float IncidentTraderMaxDistance = 130f;

    /// <summary>… and a pilot this close to it hands over what it asks for.</summary>
    internal const float IncidentTraderReach = 16f;

    /// <summary>The lost crates drift this far around the trader (units, uniform between).</summary>
    internal const float LostCargoDropMinDistance = 20f;

    internal const float LostCargoDropMaxDistance = 40f;

    private const string IncidentRemindVar = "remind_at";
    private const string IncidentTraderVar = "trader";
    private const string IncidentNeedVar = "need";
    private const string IncidentMissingVarPrefix = "missing:";

    private void RegisterFlightIncidents(Dictionary<string, IncidentHandler> table)
    {
        table[ShipFaultKey] = new IncidentHandler(ShipFaultStart)
        {
            Tick = ShipFaultTick,
            Choice = ShipFaultChoice,
            MinigameDone = ShipFaultMinigameDone,
        };
        table[LostCargoKey] = new IncidentHandler(LostCargoStart) { Tick = LostCargoTick, End = LostCargoEnd };
        table[TraderBreakdownKey] = new IncidentHandler(TraderBreakdownStart) { Tick = TraderBreakdownTick, End = TraderBreakdownEnd };
        table[StowawayKey] = new IncidentHandler(StowawayStart) { Tick = StowawayTick };
    }

    // ---------------------------------------------------------------------------------------------
    // ship_fault (#4155): the drive is down until the Start Sequence is solved (or VEGA's emergency start after two tries).
    // ---------------------------------------------------------------------------------------------

    /// <summary>Only in a calm flight (the hold keeps bandits, hunters and bosses away while it runs): the lead's drive goes
    /// down (the client effect), VEGA says so, the objective row appears and the Start Sequence opens at once.</summary>
    private bool ShipFaultStart(PlayerSession lead, Incident inc)
    {
        if (!HoldIncidentFlight(inc))
        {
            return false;
        }

        SetIncidentEffect(inc, lead, IncidentEffects.ShipFault, true);
        IncidentSay(lead, inc, ShipFaultStartLine);
        SetIncidentObjective(inc, ShipFaultChip);
        OpenIncidentMinigame(inc, lead, StartSequenceGame);
        SetFlightIncidentTime(inc, IncidentRemindVar, _uptime + ShipFaultRemindSeconds);
        return true;
    }

    /// <summary>1 Hz: the lead left the flight (a landing, a station, the ship's interior) → it ends quietly; else every
    /// <see cref="ShipFaultRemindSeconds"/> VEGA reminds the lead, with a button that opens the Start Sequence again.</summary>
    private void ShipFaultTick(Incident inc)
    {
        if (FlightIncidentLead(inc) is not { } lead)
        {
            EndIncident(inc, completed: false);
            return;
        }

        if (_uptime < FlightIncidentTime(inc, IncidentRemindVar))
        {
            return;
        }

        SetFlightIncidentTime(inc, IncidentRemindVar, _uptime + ShipFaultRemindSeconds);
        IncidentSay(lead, inc, ShipFaultRemindLine, null, (ShipFaultRestartLabel, ShipFaultRestartChoice));
    }

    /// <summary>The reminder's button (the lead only): the Start Sequence opens again.</summary>
    private void ShipFaultChoice(Incident inc, PlayerSession who, string choice)
    {
        if (choice != ShipFaultRestartChoice || who.State.PlayerId != inc.LeadPlayerId)
        {
            return;
        }

        OpenIncidentMinigame(inc, who, StartSequenceGame);
        SetFlightIncidentTime(inc, IncidentRemindVar, _uptime + ShipFaultRemindSeconds);
    }

    /// <summary>The drive runs again: the effect off, VEGA's line (played or her emergency start), the knowledge only for a
    /// played run, the Start Sequence into the player's DataQubes collection the first time, done.</summary>
    private void ShipFaultMinigameDone(Incident inc, PlayerSession who, bool skipped)
    {
        if (who.State.PlayerId != inc.LeadPlayerId)
        {
            return;
        }

        SetIncidentEffect(inc, who, IncidentEffects.ShipFault, false);
        IncidentSay(who, inc, skipped ? ShipFaultDoneSkipLine : ShipFaultDoneLine);
        if (!skipped)
        {
            IncidentReward(inc, who, inc.Def.Knowledge, inc.Def.Reward);
        }

        if (UnlockStartSequence(who))
        {
            IncidentSay(who, inc, ShipFaultUnlockedLine);
        }

        CompleteIncident(inc);
    }

    /// <summary>
    /// Adds the Start Sequence to the player's DataQubes collection — the only way to get it: a data cube draws from the
    /// first games of the catalogue only, so that a new game never changes an existing cube. The same steps as a cube's
    /// download (<c>HandleUnlockGame</c>) without the cube: the key must be in the bundled catalogue (when one is bundled),
    /// the collection is sent and the player saved. True when it was newly added.
    /// </summary>
    private bool UnlockStartSequence(PlayerSession s)
    {
        var catalog = MinigameKeys();
        if ((catalog.Count > 0 && !catalog.Contains(StartSequenceGame)) || !s.State.UnlockedGames.Add(StartSequenceGame))
        {
            return false;
        }

        SendGameUnlocks(s);
        _repo.SavePlayer(s.State);
        return true;
    }

    /// <summary>A hyperjump, a jump to another body or a wormhole passage of a pilot whose drive is down is refused with
    /// the reason (true = refused). Hooked at the top of <c>HyperjumpToSystem</c>, <c>TraverseWormhole</c> and
    /// <c>HandleTravelIntent</c>.</summary>
    private bool ShipFaultRefusesJump(PlayerSession s)
    {
        if (_incidents.Count == 0)
        {
            return false;
        }

        string pid = s.State.PlayerId;
        foreach (var inc in _incidents)
        {
            if (!inc.Ended && inc.Key == ShipFaultKey && inc.Effects.TryGetValue(pid, out var kinds)
                && kinds.Contains(IncidentEffects.ShipFault) && AtIncidentPlace(s, inc))
            {
                RejectSpace(s, ShipFaultNoJumpReason);
                return true;
            }
        }

        return false;
    }

    // ---------------------------------------------------------------------------------------------
    // lost_cargo (#4156): a held trader, three crates drifting around it; all of them back at once pays a finder's reward.
    // ---------------------------------------------------------------------------------------------

    /// <summary>A trader warps in 90–130 units from the lead and holds its position; one crate per stack of the definition's
    /// goods drifts 20–40 units around it. Everyone in the flight hears the call; the objective row appears.</summary>
    private bool LostCargoStart(PlayerSession lead, Incident inc)
    {
        var goods = inc.Def.Goods.Where(g => g.Count > 0 && _content.GetItem(g.Item) is not null).ToList();
        if (goods.Count == 0 || IncidentInstance(inc) is null || SpawnIncidentTrader(inc, lead) is not { } trader)
        {
            return false;
        }

        foreach (var g in goods)
        {
            var at = FlightPointAround(trader.Pos, LostCargoDropMinDistance, LostCargoDropMaxDistance, inc.Rng);
            AddIncidentSpaceEntity(inc, NewFloatingDrop(at, new List<ItemAmount> { new(g.Item, g.Count) }));
        }

        inc.SpaceWaypointId = trader.PoseId; // the radar and the edge arrow lead to the waiting trader
        IncidentSayAll(inc, LostCargoStartLine, new[] { trader.Name });
        SetIncidentObjective(inc, LostCargoChip);
        return true;
    }

    private void LostCargoTick(Incident inc)
        => IncidentTraderHandOver(inc, inc.Def.Goods, LostCargoThanksLine, LostCargoMissingLine);

    /// <summary>Not handed back: the trader jumps away with the flash; the crates still floating are removed by the generic
    /// cleanup (they are the incident's space entities).</summary>
    private void LostCargoEnd(Incident inc, bool completed)
    {
        if (!completed)
        {
            ReleaseIncidentTrader(inc, jumpNow: true);
        }
    }

    // ---------------------------------------------------------------------------------------------
    // trader_breakdown (#4157): a held trader needs one energy cell.
    // ---------------------------------------------------------------------------------------------

    /// <summary>A trader with a breakdown hangs 90–130 units from the lead and radios for one of the definition's need sets
    /// (one energy cell).</summary>
    private bool TraderBreakdownStart(PlayerSession lead, Incident inc)
    {
        var sets = inc.Def.Needs.Where(n => n.Items.Count > 0 && n.Items.All(a => _content.GetItem(a.Item) is not null)).ToList();
        if (sets.Count == 0 || IncidentInstance(inc) is null)
        {
            return false;
        }

        int pick = inc.Def.Needs.IndexOf(sets[inc.Rng.Next(sets.Count)]);
        if (SpawnIncidentTrader(inc, lead) is not { } trader)
        {
            return false;
        }

        inc.Vars[IncidentNeedVar] = pick.ToString(CultureInfo.InvariantCulture);
        inc.SpaceWaypointId = trader.PoseId; // the radar and the edge arrow lead to the waiting trader
        IncidentSayAll(inc, TraderBreakdownStartLine, new[] { trader.Name });
        SetIncidentObjective(inc, TraderBreakdownChip);
        return true;
    }

    private void TraderBreakdownTick(Incident inc)
    {
        if (inc.Vars.TryGetValue(IncidentNeedVar, out var v)
            && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out int pick) && pick >= 0 && pick < inc.Def.Needs.Count)
        {
            IncidentTraderHandOver(inc, inc.Def.Needs[pick].Items, TraderBreakdownThanksLine, TraderBreakdownMissingLine);
        }
    }

    /// <summary>Nobody helped: the trader leaves quietly — it flies off and warps out at the edge of the scene.</summary>
    private void TraderBreakdownEnd(Incident inc, bool completed)
    {
        if (!completed)
        {
            ReleaseIncidentTrader(inc, jumpNow: false);
        }
    }

    // ---------------------------------------------------------------------------------------------
    // The held trader (shared by lost_cargo and trader_breakdown).
    // ---------------------------------------------------------------------------------------------

    /// <summary>Coins a trader (the ambient traders' own ship, name and tint) and warps it in 90–130 units from the lead,
    /// facing them and held in place. Null — with nothing done — when the flight or the ship content is missing.</summary>
    private NpcTrader? SpawnIncidentTrader(Incident inc, PlayerSession lead)
    {
        if (IncidentInstance(inc) is not { } instance || CoinTrader(inc.Rng) is not { } trader)
        {
            return null;
        }

        var near = PilotPositionIn(instance, lead.State.PlayerId);
        trader.Pos = FlightPointAround(near, IncidentTraderMinDistance, IncidentTraderMaxDistance, inc.Rng);
        trader.Target = trader.Pos;
        trader.HeldByIncident = true;
        trader.Phase = NpcTraderPhase.Cruising;
        trader.Yaw = (float)Math.Atan2(near.X - trader.Pos.X, near.Z - trader.Pos.Z) * Rad2Deg;
        instance.Traders.Add(trader);
        ShowTraderHull(instance, trader);
        BroadcastWarpFx(instance, trader.Pos, arriving: true);
        BroadcastSpaceState(instance);
        inc.Vars[IncidentTraderVar] = trader.Id;
        _log.Info($"Incident trader '{trader.Name}' ({trader.ShipType}) holds in {instance.Id} for {inc.Key} ({inc.Id}).");
        return trader;
    }

    /// <summary>The incident's held trader in its flight, or null (gone with the flight, or already sent away).</summary>
    private static NpcTrader? IncidentTrader(Incident inc, SpaceInstance instance)
        => inc.Vars.TryGetValue(IncidentTraderVar, out var id) ? instance.Traders.FirstOrDefault(t => t.Id == id && t.HeldByIncident) : null;

    /// <summary>Sends the incident's trader away: at once with the warp flash (<paramref name="jumpNow"/>), or flying off to
    /// the edge of the scene, where the ambient traffic's own departure flashes it out.</summary>
    private void ReleaseIncidentTrader(Incident inc, bool jumpNow)
    {
        if (IncidentInstance(inc) is not { } instance || IncidentTrader(inc, instance) is not { } trader)
        {
            return;
        }

        trader.HeldByIncident = false;
        if (jumpNow)
        {
            BroadcastWarpFx(instance, trader.Pos, arriving: false);
            RemoveTrader(instance, trader);
        }
        else
        {
            SetExitTarget(instance, trader);
            FaceTarget(trader);
            trader.Phase = NpcTraderPhase.Departing;
        }

        BroadcastSpaceState(instance);
    }

    /// <summary>
    /// 1 Hz: the first pilot (not on a spacewalk) within <see cref="IncidentTraderReach"/> of the held trader whose ship and
    /// backpack hold ALL of <paramref name="wanted"/> hands it over at once — the items are taken, the definition's reward
    /// and knowledge paid to that pilot, the trader thanks them and jumps away, done. A pilot who comes close without all of
    /// it hears <paramref name="missingLine"/> once.
    /// </summary>
    private void IncidentTraderHandOver(Incident inc, IReadOnlyList<ItemAmount> wanted, string thanksLine, string missingLine)
    {
        if (wanted.Count == 0 || IncidentInstance(inc) is not { } instance || IncidentTrader(inc, instance) is not { } trader)
        {
            return;
        }

        float reach2 = IncidentTraderReach * IncidentTraderReach;
        foreach (var pilot in IncidentPlayers(inc))
        {
            string pid = pilot.State.PlayerId;
            if (pilot.State.InEva || PilotPositionIn(instance, pid).DistanceSquared(trader.Pos) > reach2)
            {
                continue;
            }

            Serve(pilot); // the pool reads this pilot's ship
            var pool = new MaterialPool(_content, pilot.State, _ship);
            if (!pool.Has(wanted))
            {
                if (!inc.Vars.ContainsKey(IncidentMissingVarPrefix + pid))
                {
                    inc.Vars[IncidentMissingVarPrefix + pid] = "1";
                    IncidentSay(pilot, inc, missingLine, new[] { trader.Name });
                }

                continue;
            }

            pool.Remove(wanted);
            SendInventory(pilot);
            IncidentReward(inc, pilot, inc.Def.Knowledge, inc.Def.Reward);
            inc.SpaceWaypointId = string.Empty; // the trader is about to jump away: the thanks point nowhere
            IncidentSay(pilot, inc, thanksLine, new[] { trader.Name });
            ReleaseIncidentTrader(inc, jumpNow: true);
            CompleteIncident(inc);
            return;
        }
    }

    // ---------------------------------------------------------------------------------------------
    // Small shared helpers.
    // ---------------------------------------------------------------------------------------------

    /// <summary>The incident's lead while they are still at its place, else null.</summary>
    private PlayerSession? FlightIncidentLead(Incident inc)
        => FindSessionByPlayerId(inc.LeadPlayerId) is { } s && AtIncidentPlace(s, inc) ? s : null;

    /// <summary>Whether a flight entity is one an open incident brought (its crates are never stashed or saved as salvage).</summary>
    private bool IsIncidentSpaceEntity(string id)
    {
        foreach (var inc in _incidents)
        {
            if (!inc.Ended && inc.SpaceEntityIds.Contains(id))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>A point between <paramref name="min"/> and <paramref name="max"/> units from <paramref name="centre"/>, in a
    /// random direction around it, at most 10 units above or below.</summary>
    private static Vector3f FlightPointAround(Vector3f centre, float min, float max, Random rng)
    {
        double a = rng.NextDouble() * Math.PI * 2.0;
        float r = min + ((float)rng.NextDouble() * (max - min));
        float dy = (float)((rng.NextDouble() * 20.0) - 10.0);
        float flat = (float)Math.Sqrt(Math.Max(0f, (r * r) - (dy * dy)));
        return new Vector3f(centre.X + ((float)Math.Cos(a) * flat), centre.Y + dy, centre.Z + ((float)Math.Sin(a) * flat));
    }

    private static double FlightIncidentTime(Incident inc, string key)
        => inc.Vars.TryGetValue(key, out var v) && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out double t) ? t : 0.0;

    private static void SetFlightIncidentTime(Incident inc, string key, double at)
        => inc.Vars[key] = at.ToString("R", CultureInfo.InvariantCulture);

    /// <summary>Test seam: the held trader of an open flight incident (null when there is none or it was sent away).</summary>
    internal NpcTrader? IncidentTraderForTest(string incidentId)
        => FindIncident(incidentId) is { } inc && IncidentInstance(inc) is { } instance ? IncidentTrader(inc, instance) : null;
}
