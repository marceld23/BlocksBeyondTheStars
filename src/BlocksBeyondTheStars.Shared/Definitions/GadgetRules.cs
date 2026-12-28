// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// The refusal of a powered tool when the suit is too empty (<c>@no_energy</c>). The drill's sentence tells the player to
/// switch to a drill that needs none, which helps nobody with a medkit or a flare gun in hand. The client picks the
/// sentence by the refused action, so the token on the wire stays the one every older client knows.
/// </summary>
public static class GadgetRules
{
    /// <summary>The action the server refuses a hand gadget under.</summary>
    public const string Action = "gadget";

    /// <summary>The locale key of a gadget's sentence.</summary>
    public const string NoEnergyGadgetKey = "srv.gadget.no_energy";

    /// <summary>The locale key of the drill's sentence.</summary>
    public const string NoEnergyDrillKey = "ui.mine.no_energy";

    /// <summary>The sentence for a tool refused under <paramref name="action"/> because the suit is too empty.</summary>
    public static string NoEnergyKey(string? action) => action == Action ? NoEnergyGadgetKey : NoEnergyDrillKey;
}
