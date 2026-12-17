// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// A buildable ship module (the second progression step after its blueprint is
/// unlocked), loaded from <c>data/ship_modules.json</c>. Stats are intentionally a
/// free-form key→value map so new module effects can be added without code changes.
/// </summary>
public sealed class ShipModuleDefinition
{
    public string Key { get; set; } = string.Empty;
    public string NameKey { get; set; } = string.Empty;
    public string DescriptionKey { get; set; } = string.Empty;

    /// <summary>Blueprint that must be unlocked before this module can be built.</summary>
    public string? RequiredBlueprint { get; set; }

    /// <summary>Whether this module is mandatory and cannot be removed (cockpit, power, life support).</summary>
    public bool Mandatory { get; set; }

    /// <summary>Whether a city's tuning garage may fit this module (#4214, the <c>"tuning"</c> flag in
    /// <c>data/ship_modules.json</c>): a player on foot at a <see cref="TuningGarage.ConsoleBlock"/> has it fitted to their
    /// parked ship without the blueprint and without a workshop, for <see cref="TuningGarage.CreditPrice"/> credits. Each console offers
    /// <see cref="TuningGarage.OffersPerConsole"/> of these (<see cref="TuningGarage.Offers"/>). Default false.</summary>
    public bool Tuning { get; set; }

    /// <summary>#4433: a module that only comes with a ship (the <c>"builtIn"</c> flag in <c>data/ship_modules.json</c>):
    /// it is fitted when the ship is built or claimed, and it can neither be built into another ship nor taken out. The
    /// Guardian scanner and the small hold of the Guardian drone are built in. Default false.</summary>
    public bool BuiltIn { get; set; }

    /// <summary>Share of a removed module's build cost that comes back as parts (per item, rounded down) —
    /// the same rate as disassembling an item (#1269).</summary>
    public const float SalvageRate = 0.5f;

    /// <summary>Modules that never come out again: the hull essentials (<see cref="Mandatory"/>), the walk-up
    /// stations that are part of the parked hull (workshop, medbay, quarters) and the basic hold every ship
    /// is born with, and a module that only comes with a ship (<see cref="BuiltIn"/>). Everything else — weapons, expansions, generators, arrays, AI cores — is removable
    /// with salvage (#1269). One rule for server (refuses) and client (hides the button).</summary>
    public bool Removable => !Mandatory && !BuiltIn && Key is not ("workshop" or "medbay" or "quarters" or "cargo_hold_basic");

    /// <summary>Resources consumed to build the module.</summary>
    public List<ItemAmount> BuildCost { get; set; } = new();

    /// <summary>Lower tiers this module takes out when it is built (#2240) — the AI core Mk3 replaces the Mk2, the
    /// Quantum scanner the Deep scanner. The replaced module comes out with the usual salvage, so a tier upgrade never
    /// leaves the obsolete part in the rack, fully paid.</summary>
    public List<string> Replaces { get; set; } = new();

    /// <summary>
    /// Stat contributions, e.g. "cargo_capacity": 200, "oxygen_production": 5.
    /// Aggregated by the server to compute the ship's effective stats.
    /// </summary>
    public Dictionary<string, double> Stats { get; set; } = new();

    /// <summary>The look of this module's effect in space (#2152): a weapon's shot, the tractor beam, the scanner
    /// sweep, the shield shimmer, the warp — the <c>"fx"</c> object in <c>data/ship_modules.json</c>. Cosmetic only;
    /// null = the client's fallback by weapon class and module key.</summary>
    public FxDefinition? Fx { get; set; }
}
