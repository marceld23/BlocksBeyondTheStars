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
using BlocksBeyondTheStars.Shared.Story;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// What the random mini events' handlers call (#4152): VEGA lines with buttons and their answers, the map marker, the
/// objective row, the rewards, the client effects and the minigames. The world side — NPCs, NPC talk, voxel objects, ground
/// spots and the generic cleanup — is in <c>GameServerIncidentWorld.cs</c>.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The marker id prefix of an incident's site (<c>incident:&lt;id&gt;</c>).</summary>
    internal const string IncidentMarkerIdPrefix = "incident:";

    /// <summary>The marker's icon (5 = star) and colour index.</summary>
    private const int IncidentMarkerIcon = 5;
    private const int IncidentMarkerColor = 4;

    /// <summary>The kind of VEGA line an incident speaks (3 = system: never muted by the hints switch).</summary>
    private const byte IncidentLineKind = 3;

    /// <summary>The game event of a completed incident's payout (<see cref="GameEventKeys.IncidentDone"/>) and its counter
    /// prefix in <c>PlayerState.StepProgress</c> (<c>incident:&lt;key&gt;</c>).</summary>
    internal const string IncidentCounterPrefix = "incident:";

    // ---------------------------------------------------------------------------------------------
    // VEGA lines with buttons.
    // ---------------------------------------------------------------------------------------------

    /// <summary>VEGA says <paramref name="lineKey"/> (its <c>{0}</c>, <c>{1}</c> … from <paramref name="args"/>, display
    /// strings) to one player, with up to two buttons: each a (label key, choice word). A button comes back as the incident's
    /// <see cref="IncidentHandler.Choice"/> with that word. A client that draws no buttons (no <c>choices1</c>) hears the plain
    /// line — the incident then simply runs out. The objective chip rides along as on every VEGA line.</summary>
    internal void IncidentSay(PlayerSession s, Incident inc, string lineKey, string[]? args = null, params (string LabelKey, string Choice)[] choices)
    {
        var line = new ShipAiLine
        {
            LineKey = lineKey,
            LineArg = args is { Length: > 0 } ? string.Join("\u001F", args) : string.Empty,
            Kind = IncidentLineKind,
            SpaceWaypointId = inc.SpaceWaypointId,
        };
        if (s.SupportsChoices && choices.Length > 0)
        {
            line.Choices = choices
                .Select(c => ShipAiChoices.Encode(c.LabelKey, IncidentWire.ChoiceAction, inc.Id, c.Choice))
                .ToArray();
        }

        SendVegaWithObjective(s, line);
    }

    /// <summary><see cref="IncidentSay"/> to everyone at the incident's place.</summary>
    internal void IncidentSayAll(Incident inc, string lineKey, string[]? args = null, params (string LabelKey, string Choice)[] choices)
    {
        foreach (var s in IncidentPlayers(inc))
        {
            IncidentSay(s, inc, lineKey, args, choices);
        }
    }

    /// <summary>A VEGA button of an incident (<see cref="StoryPackIntent"/> with <see cref="IncidentWire.ChoiceAction"/>): the
    /// open incident's Choice handler, for a player who is at its place. Anything else is ignored.</summary>
    private void HandleIncidentChoice(PlayerSession s, string? incidentId, string? choice)
    {
        if (FindIncident(incidentId) is not { } inc || !AtIncidentPlace(s, inc) || HandlerOf(inc)?.Choice is not { } handle)
        {
            return;
        }

        RunIncident(inc, "Choice", () => handle(inc, s, choice ?? string.Empty));
    }

    /// <summary>The player's locale text of <paramref name="key"/> with <c>{0}</c>, <c>{1}</c> … filled in (for a dialog line,
    /// which goes out as resolved text).</summary>
    internal string IncidentText(PlayerSession s, string key, params string[] args)
    {
        string text = Localize(s.Locale, key);
        for (int i = 0; i < args.Length; i++)
        {
            text = text.Replace("{" + i.ToString(CultureInfo.InvariantCulture) + "}", args[i]);
        }

        return text;
    }

    // ---------------------------------------------------------------------------------------------
    // The map marker.
    // ---------------------------------------------------------------------------------------------

    /// <summary>Puts the incident's marker at <paramref name="at"/> with the label key (and its <c>{0}</c>), and sends the
    /// marker view of everyone at the place again. Planet, station and ship places only (a flight has no map).</summary>
    internal void SetIncidentSite(Incident inc, Vector3f at, string labelKey, string labelArg = "")
    {
        if (inc.Ended || inc.Place == IncidentPlaceKind.Flight)
        {
            return;
        }

        inc.Site = at;
        inc.HasSite = true;
        inc.MarkerLabelKey = labelKey ?? string.Empty;
        inc.MarkerLabelArg = labelArg ?? string.Empty;
        foreach (var s in IncidentPlayers(inc))
        {
            SendMarkers(s);
        }
    }

    /// <summary>Takes the incident's marker away (the marker views of everyone at the place are sent again).</summary>
    internal void ClearIncidentSite(Incident inc)
    {
        if (!inc.HasSite)
        {
            return;
        }

        inc.HasSite = false;
        foreach (var s in IncidentPlayers(inc))
        {
            SendMarkers(s);
        }
    }

    /// <summary>The marker of the open incident with a site on <paramref name="loc"/> — every player there sees it (an
    /// incident is shared). Added to the marker view by <c>MarkerSystem.MarkersFor</c>.</summary>
    private void AddIncidentMarkers(PlayerSession viewer, string loc, List<NetMarker> into)
    {
        if (_incidents.Count == 0)
        {
            return;
        }

        foreach (var inc in _incidents)
        {
            if (!inc.Ended && inc.HasSite && inc.Place != IncidentPlaceKind.Flight && string.Equals(inc.LocationId, loc, StringComparison.Ordinal))
            {
                into.Add(new NetMarker
                {
                    Id = IncidentMarkerIdPrefix + inc.Id,
                    OwnerId = viewer.State.PlayerId,
                    X = inc.Site.X,
                    Y = inc.Site.Y,
                    Z = inc.Site.Z,
                    Icon = IncidentMarkerIcon,
                    Color = IncidentMarkerColor,
                    // The client reads LabelKey only for a story marker, so the label also travels as display text in the
                    // viewer's own language (a marker view is built per viewer). Keep marker labels to a short noun.
                    Label = inc.MarkerLabelKey.Length == 0 ? string.Empty : IncidentText(viewer, inc.MarkerLabelKey, inc.MarkerLabelArg),
                    LabelKey = inc.MarkerLabelKey,
                    LabelArg = inc.MarkerLabelArg,
                });
            }
        }
    }

    // ---------------------------------------------------------------------------------------------
    // The objective row.
    // ---------------------------------------------------------------------------------------------

    /// <summary>Sets the incident's objective row (the last rank of the chip order — shown on the chip only when nothing else
    /// is, and as one row under "Show all objectives") and refreshes the chips of everyone at the place. An empty key takes
    /// the row away.</summary>
    internal void SetIncidentObjective(Incident inc, string chipKey, string arg = "")
    {
        if (inc.Ended)
        {
            return;
        }

        inc.ChipKey = chipKey ?? string.Empty;
        inc.ChipArg = arg ?? string.Empty;
        foreach (var s in IncidentPlayers(inc))
        {
            SendVegaObjective(s);
        }
    }

    /// <summary>The incident row of the chip order (its last rank, from <c>ChipCandidates</c>), or null.</summary>
    private VegaChip? IncidentChip(PlayerSession session, bool tutorialActive)
        => IncidentOf(session) is { ChipKey.Length: > 0 } inc
            ? new VegaChip(inc.ChipKey, inc.ChipArg, 0, 0, ObjectiveSources.Incident, tutorialActive)
            : null;

    /// <summary>After a start or an end: the marker views and objective chips of the given players.</summary>
    private void RefreshIncidentViews(Incident inc, List<PlayerSession> players)
    {
        foreach (var s in players)
        {
            if (inc.Place != IncidentPlaceKind.Flight)
            {
                SendMarkers(s);
            }

            SendVegaObjective(s);
        }
    }

    // ---------------------------------------------------------------------------------------------
    // Rewards.
    // ---------------------------------------------------------------------------------------------

    /// <summary>
    /// Pays one player for the incident — once per player per incident (false when already paid): <paramref name="knowledge"/>
    /// knowledge points and the items (into the backpack, the ship's cargo aboard; what does not fit is dropped beside them),
    /// counts <c>StepProgress["incident:&lt;key&gt;"]</c> up, raises <see cref="GameEventKeys.IncidentDone"/> with the key and
    /// saves the player.
    /// </summary>
    internal bool IncidentReward(Incident inc, PlayerSession s, int knowledge, IEnumerable<ItemAmount>? items)
    {
        if (!inc.Rewarded.Add(s.State.PlayerId))
        {
            return false;
        }

        var list = items?.Where(a => a is not null && a.Count > 0 && _content.GetItem(a.Item) is not null).ToList() ?? new List<ItemAmount>();
        WithWorld(s.CurrentLocationId, () =>
        {
            Serve(s);
            if (list.Count > 0)
            {
                var pool = new MaterialPool(_content, s.State, _ship);
                foreach (var a in list)
                {
                    pool.Add(a.Item, a.Count);
                }

                SpillPoolOverflow(s, pool, s.State.Position.ToBlock());
            }
        });

        if (knowledge > 0)
        {
            s.State.KnowledgePoints += knowledge;
            Send(s, new ServerMessage { Text = "@srv.incident.reward:" + knowledge.ToString(CultureInfo.InvariantCulture) });
        }

        string counter = IncidentCounterPrefix + inc.Key;
        s.State.StepProgress[counter] = (s.State.StepProgress.TryGetValue(counter, out int n) ? n : 0) + 1;
        SendInventory(s); // carries the knowledge points and the new items
        RaiseGameEvent(s, GameEventKeys.IncidentDone, inc.Key);
        _repo.SavePlayer(s.State);
        return true;
    }

    /// <summary>Pays <paramref name="knowledge"/> (once per player) to every player of the place within
    /// <paramref name="range"/> of <paramref name="at"/> (a flight: of their ship). The number paid.</summary>
    internal int IncidentRewardNearby(Incident inc, Vector3f at, float range, int knowledge)
    {
        int paid = 0;
        double r2 = (double)range * range;
        foreach (var s in IncidentPlayers(inc))
        {
            var pos = inc.Place == IncidentPlaceKind.Flight && _spaceInstances.TryGetValue(inc.LocationId, out var instance)
                ? PilotPositionIn(instance, s.State.PlayerId)
                : s.State.Position;
            double d2 = inc.Place == IncidentPlaceKind.Planet && _worlds.Find(inc.LocationId) is { } w
                ? WorldConstants.WrapDistanceSquared(pos, at, w.World.Circumference)
                : DistSq(pos, at);
            if (d2 <= r2 && IncidentReward(inc, s, knowledge, null))
            {
                paid++;
            }
        }

        return paid;
    }

    // ---------------------------------------------------------------------------------------------
    // Client effects.
    // ---------------------------------------------------------------------------------------------

    /// <summary>Switches a client effect (<see cref="IncidentEffects"/>) on or off for one player (<see cref="IncidentState"/>).
    /// The director remembers what is on: a player who leaves the place, and everyone at the end, get the "off".</summary>
    internal void SetIncidentEffect(Incident inc, PlayerSession s, string kind, bool active)
    {
        string pid = s.State.PlayerId;
        if (active)
        {
            if (inc.Ended)
            {
                return;
            }

            if (!inc.Effects.TryGetValue(pid, out var kinds))
            {
                inc.Effects[pid] = kinds = new HashSet<string>(StringComparer.Ordinal);
            }

            kinds.Add(kind);
        }
        else if (!inc.Effects.TryGetValue(pid, out var kinds) || !kinds.Remove(kind))
        {
            return; // never on — nothing to switch off
        }
        else if (kinds.Count == 0)
        {
            inc.Effects.Remove(pid);
        }

        Send(s, new IncidentState { Id = inc.Id, Kind = kind, Active = active });
    }

    /// <summary>The 1 Hz pass: a player who left the place (or the server) has their effects switched off.</summary>
    private void SwitchOffEffectsOfLeavers(Incident inc)
    {
        if (inc.Effects.Count == 0)
        {
            return;
        }

        foreach (string pid in inc.Effects.Keys.ToList())
        {
            var s = FindSessionByPlayerId(pid);
            if (s is not null && AtIncidentPlace(s, inc))
            {
                continue;
            }

            if (s is not null)
            {
                foreach (string kind in inc.Effects[pid].ToList())
                {
                    Send(s, new IncidentState { Id = inc.Id, Kind = kind, Active = false });
                }
            }

            inc.Effects.Remove(pid);
        }
    }

    /// <summary>Every effect of the incident off (the generic cleanup).</summary>
    private void SwitchOffAllIncidentEffects(Incident inc)
    {
        foreach (var (pid, kinds) in inc.Effects.ToList())
        {
            if (FindSessionByPlayerId(pid) is { } s)
            {
                foreach (string kind in kinds)
                {
                    Send(s, new IncidentState { Id = inc.Id, Kind = kind, Active = false });
                }
            }
        }

        inc.Effects.Clear();
    }

    // ---------------------------------------------------------------------------------------------
    // Minigames.
    // ---------------------------------------------------------------------------------------------

    /// <summary>Opens a registered minigame (<paramref name="gameKey"/>, e.g. <c>start_sequence</c>) for one player in story
    /// mode (<see cref="StoryMinigameStart"/> with the context <c>incident:&lt;id&gt;</c>) and remembers the offer. The result
    /// comes back as the incident's <see cref="IncidentHandler.MinigameDone"/>; failed tries are counted and the window
    /// re-opened with the count, and after <see cref="IncidentWire.FailuresBeforeSkip"/> of them a skip is accepted.</summary>
    internal void OpenIncidentMinigame(Incident inc, PlayerSession s, string gameKey)
    {
        if (inc.Ended)
        {
            return;
        }

        string pid = s.State.PlayerId;
        if (!inc.MinigameOffers.TryGetValue(pid, out var offer) || !string.Equals(offer.Game, gameKey, StringComparison.Ordinal))
        {
            inc.MinigameOffers[pid] = offer = new IncidentMinigameOffer(gameKey);
        }

        SendIncidentMinigameStart(inc, s, offer);
    }

    private void SendIncidentMinigameStart(Incident inc, PlayerSession s, IncidentMinigameOffer offer)
        => Send(s, new StoryMinigameStart
        {
            Game = offer.Game,
            Context = IncidentWire.MinigameContextPrefix + inc.Id,
            Failures = offer.Failures,
        });

    /// <summary>A minigame result with an incident context: ignored unless the server opened exactly that game for this player
    /// in an open incident at their place. A skip counts only after the allowed failures; a completed run calls
    /// MinigameDone(skipped: false); anything else is one more failed try and the window opens again with the new count.</summary>
    private void HandleIncidentMinigameResult(PlayerSession s, StoryMinigameResultIntent intent)
    {
        string id = (intent.Context ?? string.Empty).Substring(IncidentWire.MinigameContextPrefix.Length);
        string pid = s.State.PlayerId;
        if (FindIncident(id) is not { } inc || !AtIncidentPlace(s, inc)
            || !inc.MinigameOffers.TryGetValue(pid, out var offer) || !string.Equals(offer.Game, intent.Game, StringComparison.Ordinal))
        {
            return; // a run the server did not open
        }

        if (intent.Skip)
        {
            if (offer.Failures >= IncidentWire.FailuresBeforeSkip)
            {
                inc.MinigameOffers.Remove(pid);
                IncidentMinigameDone(inc, s, skipped: true);
            }

            return; // a skip before the tries are up is ignored — the window keeps its game
        }

        if (intent.Completed)
        {
            inc.MinigameOffers.Remove(pid);
            IncidentMinigameDone(inc, s, skipped: false);
            return;
        }

        offer.Failures++;
        SendIncidentMinigameStart(inc, s, offer);
    }

    private void IncidentMinigameDone(Incident inc, PlayerSession s, bool skipped)
    {
        if (HandlerOf(inc)?.MinigameDone is { } done)
        {
            RunIncident(inc, "MinigameDone", () => done(inc, s, skipped));
        }
    }

    /// <summary>Test seam: the failed tries counted for the player's open minigame of the incident (-1 = no offer).</summary>
    internal int IncidentMinigameFailuresForTest(string incidentId, PlayerSession s)
        => FindIncident(incidentId) is { } inc && inc.MinigameOffers.TryGetValue(s.State.PlayerId, out var offer) ? offer.Failures : -1;
}
