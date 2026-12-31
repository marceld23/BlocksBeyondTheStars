// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Shared.Story;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>Where the steps of VEGA's projects take place (#4878).</summary>
public sealed partial class GameServer
{
    /// <summary>Whether a place to salvage that the player can reach lies in their star system.</summary>
    private bool SalvageInSystem(PlayerSession s) => NearestSalvageFor(s) is not null;

    /// <summary>
    /// The nearest place to salvage in the player's star system: a drifting wreck or a debris field that still raises
    /// <c>salvage:found</c> for them — not visited (it counts once per body and player) and not carved away. In flight the
    /// nearest to their ship, else the nearest to the world they are on. Null when there is none.
    /// </summary>
    private CelestialBody? NearestSalvageFor(PlayerSession s)
    {
        var here = ResolveLocationHostBody(BodyUnder(s)); // aboard a station or inside the ship: the world below
        if (here is null || _galaxy?.Systems.FirstOrDefault(x => x.Id == here.SystemId) is not { } system)
        {
            return null;
        }

        var salvage = system.Bodies.Where(b => b.Kind is CelestialKind.Wreck or CelestialKind.DebrisField
                                               && !IsWreckSalvaged(b.Id) && !s.State.LandedBodies.Contains(b.Id));
        string pid = s.State.PlayerId;
        if (!_playerInstance.TryGetValue(pid, out var instanceId) || !_spaceInstances.TryGetValue(instanceId, out var flight))
        {
            return salvage.OrderBy(b => Squared(b.SystemX - here.SystemX, 0f, b.SystemZ - here.SystemZ)).FirstOrDefault();
        }

        var at = PilotPositionIn(flight, pid);
        return salvage
            .Select(b => (Body: b, Contact: flight.Entities.FirstOrDefault(e => e.Id == b.Id)))
            .Where(x => x.Contact is not null)
            .OrderBy(x => Squared(x.Contact!.Position.X - at.X, x.Contact.Position.Y - at.Y, x.Contact.Position.Z - at.Z))
            .Select(x => x.Body)
            .FirstOrDefault();

        static double Squared(float x, float y, float z) => ((double)x * x) + ((double)y * y) + ((double)z * z);
    }

    /// <summary>The marker of <c>nearest_wreck</c>: the place becomes the player's space waypoint, also while they are still
    /// landed. (A wreck on the ground is no target: only one in space raises <c>salvage:found</c>.)</summary>
    private bool MarkNearestSalvage(PlayerSession s, CompiledStep step)
    {
        if (NearestSalvageFor(s) is not { } body)
        {
            return false;
        }

        SendPackLine(s, step.Pack, StoryNarratorLines.StepMarkedStation, body.Name, waypointId: body.Id);
        return true;
    }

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
