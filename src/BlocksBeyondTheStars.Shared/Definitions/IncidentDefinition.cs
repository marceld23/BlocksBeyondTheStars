// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// One random mini event ("incident", #4152) from <c>data/incidents.json</c>: where it can happen, how often it is picked
/// against the others, how long it stays open, what it pays and the free-form data its server handler reads (what a
/// stranded traveller needs, what they give back, what drifts in space). The behaviour itself is the server's handler of
/// the same key (<c>GameServerIncidents*.cs</c>); the texts live in the locale tables under <c>incident.&lt;key&gt;.*</c>.
/// Optional content: no file → no incidents.
/// </summary>
public sealed class IncidentDefinition
{
    /// <summary>Piloting the own ship in a flight instance (not on a spacewalk).</summary>
    public const string WhereFlight = "flight";

    /// <summary>On foot on a real planet or moon (not a void world, not the Other Side).</summary>
    public const string WherePlanet = "planet";

    /// <summary>On a planet and near an inhabited settlement.</summary>
    public const string WhereVillage = "village";

    /// <summary>On a planet, in the zone of an own or allied base.</summary>
    public const string WhereBase = "base";

    /// <summary>On foot aboard a station that no player built.</summary>
    public const string WhereStation = "station";

    /// <summary>Any of the places above, or aboard the own ship.</summary>
    public const string WhereAny = "any";

    /// <summary>The values <see cref="Where"/> may take.</summary>
    public static readonly string[] KnownWheres = { WhereFlight, WherePlanet, WhereVillage, WhereBase, WhereStation, WhereAny };

    /// <summary>The most knowledge points an incident may pay (rewards stay small).</summary>
    public const int MaxKnowledge = 4;

    /// <summary>Unique key — the server handler's key and the locale prefix <c>incident.&lt;key&gt;.</c>.</summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>Where it can start — one of <see cref="KnownWheres"/>.</summary>
    public string Where { get; set; } = WhereAny;

    /// <summary>The relative chance it is picked among the incidents that fit the player's situation (&gt; 0).</summary>
    public int Weight { get; set; } = 1;

    /// <summary>Seconds the incident stays open; it ends quietly when the time is up.</summary>
    public int LifetimeSeconds { get; set; } = 600;

    /// <summary>Knowledge points paid on completion (0..<see cref="MaxKnowledge"/>).</summary>
    public int Knowledge { get; set; }

    /// <summary>The items paid on completion besides the knowledge (may be empty).</summary>
    public List<ItemAmount> Reward { get; set; } = new();

    /// <summary>Alternative need sets — the handler picks one the world can grant (a crashed Tumbli ship asks for one set).</summary>
    public List<IncidentNeedSet> Needs { get; set; } = new();

    /// <summary>Alternative gift sets — the handler picks one as the thank-you.</summary>
    public List<List<ItemAmount>> Gifts { get; set; } = new();

    /// <summary>Items that drift in space or are carried (lost cargo).</summary>
    public List<ItemAmount> Goods { get; set; } = new();
}

/// <summary>One alternative set of items an incident asks for (#4152): everything handed over at once.</summary>
public sealed class IncidentNeedSet
{
    /// <summary>The items (an amount may name an item group, like <c>logs</c>).</summary>
    public List<ItemAmount> Items { get; set; } = new();

    /// <summary>The world condition the set needs — the same words as a villager's wish (<c>""</c>, <c>trees</c>,
    /// <c>flora_drop</c>, <c>mycelium</c>, <c>creatures</c>); a set the world cannot grant is never asked.</summary>
    public string Requires { get; set; } = string.Empty;
}
