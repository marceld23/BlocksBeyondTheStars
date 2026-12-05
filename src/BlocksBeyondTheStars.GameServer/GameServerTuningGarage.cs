// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The tuning garage of a city (#4214): a player ON FOOT beside a <see cref="TuningGarage.ConsoleBlock"/> has a ship module
/// fitted by the garage's mechanic — no blueprint, no workshop module, for <see cref="TuningGarage.CreditPrice"/> credits
/// (the value of the build cost × 1.5, #4233; creative mode and instant build pay nothing). It rides the ordinary <c>BuildShipModuleIntent</c> (no protocol change): <c>HandleBuildModule</c>
/// asks <see cref="TryFitAtTuningGarage"/> first, and only a player off the ship with a console in reach takes this path —
/// aboard, or on foot with no console around, the workshop path runs unchanged.
/// <para>
/// Every fact is the server's own: the console is found in the world around the player's position, its offers come from
/// its cell (<see cref="TuningGarage.Offers"/>), the price from the module's data, the ship's place from the landed-ship
/// record. "The player's ship" is their ACTIVE ship — every player has their own fleet (crews share none), and the active
/// one is the one parked on the world as <c>LandedFor(playerId)</c>: the starter ship, a crafted ship or a commissioned
/// self-built one alike. A keel still under construction is a separate record and is never "the ship".
/// </para>
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Runs the garage path when the player is off the ship and a tuning console stands within the machine box around
    /// them — then returns true (fitted or refused, the intent is handled). Otherwise false, and nothing was said or done.</summary>
    private bool TryFitAtTuningGarage(PlayerSession session, ShipModuleDefinition module)
    {
        if (session.State.AboardShip || TuningConsoleInReach(session.State) is not { } console)
        {
            return false;
        }

        FitAtTuningGarage(session, module, console);
        return true;
    }

    /// <summary>The garage's checks, the payment and the fitting, for the console on the canonical cell
    /// <paramref name="console"/>.</summary>
    private void FitAtTuningGarage(PlayerSession session, ShipModuleDefinition module, Vector3i console)
    {
        if (!TuningGarage.IsOffered(_content.ShipModules.Values, module.Key, console.X, console.Y, console.Z))
        {
            Reject(session, "build_module", "@srv.garage.not_offered");
            return;
        }

        if (!ParkedShipNear(session.State.PlayerId, console))
        {
            Reject(session, "build_module", "@srv.garage.ship_away");
            return;
        }

        if (FittedModuleRefusal(module) is { } fitted)
        {
            Reject(session, "build_module", fitted);
            return;
        }

        var p = session.State;
        bool free = !Rules.CraftingCostsMaterialsFor(p.ModeOverride) || p.InstantBuild;
        int price = TuningGarage.CreditPrice(module, _content.MarketValues);
        if (!free && price <= 0)
        {
            Reject(session, "build_module", "@srv.garage.not_offered"); // a module without a value has no price: not on sale
            return;
        }

        if (!free && !TrySpendCredits(p, price))
        {
            Reject(session, "build_module", "@srv.garage.no_credits");
            return;
        }

        // The pool still takes what a replaced lower tier salvages (FitShipModule) — the parked hold included.
        var pool = MaterialPool.WithParkedHold(_content, p, _ship);
        FitShipModule(session, module, pool, free, "srv.garage.fitted");
        _log.Info($"Tuning garage at ({console.X},{console.Y},{console.Z}) fitted '{module.Key}' for {p.Name}.");
    }

    /// <summary>The canonical cell of the tuning console nearest to the player within the trade machines' box
    /// (<see cref="MarketStock.MachineReach"/> sideways, <see cref="MarketStock.MachineReachUp"/> up and down around the
    /// player's cell — <see cref="TuningGarage.InReach"/>), or null. Nearest by squared cell distance; between equals the
    /// first in scan order (x, then y, then z, each ascending) wins. Scanned only when a module is asked for.</summary>
    private Vector3i? TuningConsoleInReach(PlayerState player)
    {
        ushort id = _content.GetBlock(TuningGarage.ConsoleBlock)?.NumericId.Value ?? 0;
        if (id == 0)
        {
            return null;
        }

        int px = (int)Math.Floor(player.Position.X);
        int py = (int)Math.Floor(player.Position.Y);
        int pz = (int)Math.Floor(player.Position.Z);
        Vector3i? best = null;
        int bestDistance = int.MaxValue;
        for (int dx = -MarketStock.MachineReach; dx <= MarketStock.MachineReach; dx++)
        {
            for (int dy = -MarketStock.MachineReachUp; dy <= MarketStock.MachineReachUp; dy++)
            {
                for (int dz = -MarketStock.MachineReach; dz <= MarketStock.MachineReach; dz++)
                {
                    int distance = dx * dx + dy * dy + dz * dz;
                    if (distance < bestDistance && _world.GetBlock(new Vector3i(px + dx, py + dy, pz + dz)).Value == id)
                    {
                        best = new Vector3i(px + dx, py + dy, pz + dz);
                        bestDistance = distance;
                    }
                }
            }
        }

        int circumference = _world.Circumference;
        return best is { } cell && circumference > 0 ? WorldConstants.CanonicalBlock(cell, circumference) : best;
    }

    /// <summary>Whether the player's active ship is parked on THIS world with its footprint centre within
    /// <see cref="TuningGarage.ShipRange"/> of the console (<see cref="TuningGarage.ShipInRange"/>). A ship in flight, in
    /// the hangar, or parked on another body is not.</summary>
    private bool ParkedShipNear(string playerId, Vector3i console)
    {
        if (!_worlds.Active.LandedShips.TryGetValue(playerId, out var rec) || !rec.Placed)
        {
            return false;
        }

        double shipX = rec.Origin.X + rec.Structure.Width / 2.0;
        double shipZ = rec.Origin.Z + rec.Structure.Length / 2.0;
        return TuningGarage.ShipInRange(console.X, console.Z, shipX, shipZ, _world.Circumference);
    }

    /// <summary>Test seam (#4214): the canonical cell of the tuning console the player stands at, or null.</summary>
    public Vector3i? TuningConsoleForTest(string playerId)
        => FindSessionByPlayerId(playerId) is { } s && !s.State.AboardShip ? TuningConsoleInReach(s.State) : null;

    /// <summary>Test seam (#4214): the footprint centre (x, z) of the player's ship parked on the active world, or null.</summary>
    public (double X, double Z)? ParkedShipCentreForTest(string playerId)
        => _worlds.Active.LandedShips.TryGetValue(playerId, out var rec) && rec.Placed
            ? (rec.Origin.X + rec.Structure.Width / 2.0, rec.Origin.Z + rec.Structure.Length / 2.0)
            : null;
}
