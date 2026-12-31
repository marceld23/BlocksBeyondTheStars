// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.GameServer;

/// <summary>Where the steps of VEGA's projects take place (#4878).</summary>
public sealed partial class GameServer
{
    /// <summary>Whether a place to salvage that the player can reach lies in their star system.</summary>
    private bool SalvageInSystem(PlayerSession s) => false;

    /// <summary>Whether the player owns a ship of this type — it need not be the active one.</summary>
    private static bool OwnsShipType(PlayerSession s, string shipType)
    {
        foreach (var ship in s.Ships.Values)
        {
            if (ship.ShipType == shipType)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether a module is fitted in one of the player's ships.</summary>
    private static bool FittedInAnyShip(PlayerSession s, string moduleKey)
    {
        foreach (var ship in s.Ships.Values)
        {
            if (ship.HasModule(moduleKey))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the backpack and the hold of the player's active ship together hold the titanium plates of a "Star Dart".</summary>
    private bool CarriesStarDartTitanium(PlayerSession s)
    {
        int need = _content.GetShip(GuardFighterShip)?.CraftCost.Find(c => c.Item == TitaniumPlateItem)?.Count ?? 0;
        int have = s.State.Inventory.CountOf(TitaniumPlateItem)
                   + (s.Ships.TryGetValue(s.ActiveShipId, out var ship) ? ship.Cargo.CountOf(TitaniumPlateItem) : 0);
        return need > 0 && have >= need;
    }
}
