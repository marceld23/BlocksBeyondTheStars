// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client.AirFlight;

/// <summary>What the touch buttons over a planet are called (#4794), where they differ from the ones on foot and in space: E is
/// LAND there, not USE. The pairs mirror <c>TouchControlsUi.Air.cs</c>.</summary>
public static class AirTouchLabels
{
    /// <summary>The text key of the button for an <c>InputAction</c>, null when the general table names it
    /// (<see cref="VegaText.TouchControlLabel"/>).</summary>
    public static string? KeyFor(string action) => action switch
    {
        "Interact" => "ui.touch.land",
        "FlightPadChooser" => "ui.touch.pads",
        "FlightTargetNext" => "ui.touch.target",
        "PlanetMap" => "ui.touch.map",
        "FlightBoost" => "ui.touch.boost",
        _ => null,
    };
}
