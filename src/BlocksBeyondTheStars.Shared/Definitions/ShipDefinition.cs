// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// A craftable ship type / design (data-driven, <c>data/ships.json</c>). Defines the base
/// combat stats, the hull design footprint the server stamps into the world, the cargo size,
/// the modules it starts with, and the blueprint + cost to craft it. The "starter" type has no
/// blueprint/cost (every player owns it).
/// </summary>
public sealed class ShipDefinition
{
    public string Key { get; set; } = string.Empty;
    public string NameKey { get; set; } = string.Empty;
    public string DescriptionKey { get; set; } = string.Empty;

    public float BaseHull { get; set; } = 100f;
    public float BaseShield { get; set; }

    /// <summary>Flight handling, relative to the balanced starter (1.0). Higher = faster cruise speed
    /// (<see cref="FlightSpeed"/>) and snappier turning (<see cref="Handling"/>). Presentation-side in
    /// the space view today; archetypes: hauler slow/sluggish, scout fast/agile.</summary>
    public float FlightSpeed { get; set; } = 1f;
    public float Handling { get; set; } = 1f;

    /// <summary>#3760: the factor on the damage of every weapon this ship fires (a combat hull hits harder). 1 = none.</summary>
    public float WeaponDamage { get; set; } = 1f;

    /// <summary>#3760: the factor on the top speed while the boost is on; 0 = the default
    /// (<see cref="ShipManeuverRules.DefaultBoostPower"/>).</summary>
    public float BoostPower { get; set; }

    /// <summary>#3760: seconds a full boost charge lasts; 0 = the default
    /// (<see cref="ShipManeuverRules.DefaultBoostSeconds"/>).</summary>
    public float BoostSeconds { get; set; }

    /// <summary>#3760: seconds between two barrel rolls; 0 = derived from <see cref="Handling"/>
    /// (<see cref="ShipManeuverRules.RollCooldownFor"/>).</summary>
    public float RollCooldown { get; set; }

    /// <summary>Interior footprint (odd numbers read best) + height; drives the stamped hull size.</summary>
    public int InteriorWidth { get; set; } = 5;
    public int InteriorLength { get; set; } = 7;
    public int Height { get; set; } = 4;

    /// <summary>Blueprint that must be unlocked to craft this ship (null/empty = always available).</summary>
    public string? RequiredBlueprint { get; set; }

    /// <summary>Resources consumed to craft the ship.</summary>
    public List<ItemAmount> CraftCost { get; set; } = new();

    /// <summary>Modules the ship is built with.</summary>
    public List<string> StartModules { get; set; } = new();

    /// <summary>Optional voxel layout key (a <see cref="ShipLayout"/> in <c>data/ship_layouts/</c>): when
    /// set, the server stamps that exact design instead of the parametric box. Null = parametric box.</summary>
    public string? Layout { get; set; }

    /// <summary>#4436: the side the space enemies take this ship for. <see cref="FactionGuardian"/> = the Guardian patrols
    /// hold their fire on it until its pilot shoots at one of them. Null = nobody's.</summary>
    public string? Faction { get; set; }

    /// <summary>The <see cref="Faction"/> of a Guardian ship.</summary>
    public const string FactionGuardian = "guardian";

    /// <summary>#4434: this ship has no boost — the boost key does nothing and the boost bar is not shown.</summary>
    public bool NoBoost { get; set; }

    /// <summary>#4784: this ship has no cabin: its pilot sits in an open seat (JSON <c>openCockpit</c>). Its layout needs a
    /// helm, a seat with free sky above it and a place to stand (<see cref="OpenCockpitRules"/>). No raider or trader flies
    /// it, no wreck is made of it, nobody visits it and nobody hides in it.</summary>
    public bool OpenCockpit { get; set; }

    /// <summary>#4433: how this ship appears as a wreck. Null = the rules every ship has: it joins every pool that draws
    /// from the ship list, its wreck is human or alien by the draw, and claiming it costs nothing beyond the repair.</summary>
    public ShipWreckRules? Wreck { get; set; }

    /// <summary>#4433: this ship exists as a wreck only — it is never crafted, never granted and never flown by a raider or
    /// a trader (<see cref="ShipWreckRules.Only"/>).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool WreckOnly => Wreck is { Only: true };

    /// <summary>#4784: whether this ship is in the pools the world draws from by chance (raiders, traders, the box wrecks). A
    /// wreck-only ship and one with an open cockpit are left out BEFORE the draw, so adding one changes no existing world.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool InSharedPools => !WreckOnly && !OpenCockpit;

    /// <summary>#3520: the literal name of a user ship (<see cref="UserShip"/>), which has no locale entry — null for every
    /// shipped ship, whose name is <see cref="NameKey"/>. Never read from <c>data/ships.json</c>.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string? DisplayName { get; set; }

    /// <summary>#3520: the literal description of a user ship; null for a shipped ship (<see cref="DescriptionKey"/>).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string? DisplayDescription { get; set; }
}
