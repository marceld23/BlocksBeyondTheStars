// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Globalization;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// The tuning garage of a city (#4214): its mechanic fits a few ship modules to a player's parked ship at the garage's
/// <see cref="ConsoleBlock"/> — without the module's blueprint and without a workshop module, for more material than
/// building the module yourself (<see cref="Price"/>). Not every module and not everywhere: only the modules flagged
/// <see cref="ShipModuleDefinition.Tuning"/>, and each console offers its own <see cref="OffersPerConsole"/> of them, picked
/// from the console's cell (<see cref="Offers"/>).
/// <para>
/// Pure, deterministic rules shared by the server (which decides), the client (which shows the screen and the prompt) and
/// the tests — no world or server types, no <see cref="System.Random"/>, netstandard2.1. The pick is a hash of the cell
/// through <see cref="StableHashing"/> under its own lane (<see cref="OfferLane"/>), so the same console offers the same
/// modules to every player, in every session, without a stored value or a message.
/// </para>
/// <para>
/// <b>Cells.</b> <see cref="Offers"/> takes the console's CANONICAL cell (inside the world's wrap domain, as the server stores
/// it). A cell read off the scene may lie past a seam: use <see cref="OffersForSceneCell"/>, which wraps it first.
/// </para>
/// </summary>
public static class TuningGarage
{
    /// <summary>The block key of the garage's console — the one block a player stands beside to have a module fitted.</summary>
    public const string ConsoleBlock = "tuning_console";

    /// <summary>How many of the tuning modules one console offers.</summary>
    public const int OffersPerConsole = 4;

    /// <summary>What the garage charges, as a factor on the module's own build cost (every count, rounded up).</summary>
    public const double PriceFactor = 1.5;

    /// <summary>How far (in blocks, horizontally, the short way round the seams) the player's parked ship may stand from
    /// the console: the ship stands in or right beside this city. A city's box is 128 wide with the spaceport in one corner
    /// (a garage at the far edge is about 170 blocks from the landing fields), and in Earth's metropolises the landing field
    /// is at the centre with districts over 200 blocks away — 256 covers every case without reaching across the planet.</summary>
    public const int ShipRange = 256;

    /// <summary>The hash lane of the offer pick. Bit-frozen once shipped: changing it moves every console's offers.</summary>
    public const string OfferLane = "tuning_garage_offer";

    /// <summary>The tuning modules (<see cref="ShipModuleDefinition.Tuning"/>) of <paramref name="modules"/>, sorted by key
    /// (ordinal) — the order of the data file never matters.</summary>
    public static List<ShipModuleDefinition> TuningModules(IEnumerable<ShipModuleDefinition> modules)
    {
        var list = new List<ShipModuleDefinition>();
        foreach (var m in modules)
        {
            if (m != null && m.Tuning && !string.IsNullOrEmpty(m.Key))
            {
                list.Add(m);
            }
        }

        list.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
        return list;
    }

    /// <summary>
    /// The module keys the console on the canonical cell (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>)
    /// offers: <see cref="OffersPerConsole"/> distinct tuning modules, sorted by key (ordinal). The pick is a partial
    /// Fisher–Yates shuffle of the key-sorted tuning modules, each step's index drawn from
    /// <see cref="StableHashing"/> of <c>"tuning_garage_offer|x|y|z|step"</c> — stable for a cell, well mixed between cells.
    /// With <see cref="OffersPerConsole"/> or fewer tuning modules the console offers all of them; with none, nothing.
    /// </summary>
    public static List<string> Offers(IEnumerable<ShipModuleDefinition> modules, int x, int y, int z)
    {
        var pool = TuningModules(modules);
        var keys = new List<string>(pool.Count);
        foreach (var m in pool)
        {
            keys.Add(m.Key);
        }

        if (keys.Count <= OffersPerConsole)
        {
            return keys;
        }

        string cell = string.Join("|", OfferLane, x.ToString(CultureInfo.InvariantCulture), y.ToString(CultureInfo.InvariantCulture),
            z.ToString(CultureInfo.InvariantCulture));
        for (int step = 0; step < OffersPerConsole; step++)
        {
            int pick = step + StableHashing.Index(cell + "|" + step.ToString(CultureInfo.InvariantCulture), keys.Count - step);
            (keys[step], keys[pick]) = (keys[pick], keys[step]);
        }

        var offers = keys.GetRange(0, OffersPerConsole);
        offers.Sort(string.CompareOrdinal);
        return offers;
    }

    /// <summary><see cref="Offers"/> for a cell read off the scene (unbounded): the cell is first wrapped into the canonical
    /// domain of a world of <paramref name="circumference"/> (0 or less: no wrapping), so a console across the seam offers the
    /// same modules to every player.</summary>
    public static List<string> OffersForSceneCell(IEnumerable<ShipModuleDefinition> modules, int x, int y, int z, int circumference)
    {
        if (circumference > 0)
        {
            x = WorldConstants.WrapX(x, circumference);
            z = WorldConstants.WrapZ(z, circumference);
        }

        return Offers(modules, x, y, z);
    }

    /// <summary>Whether the console on the canonical cell offers the module <paramref name="moduleKey"/>.</summary>
    public static bool IsOffered(IEnumerable<ShipModuleDefinition> modules, string moduleKey, int x, int y, int z)
        => !string.IsNullOrEmpty(moduleKey) && Offers(modules, x, y, z).Contains(moduleKey);

    /// <summary>What the garage charges for fitting <paramref name="module"/>: its build cost with every count multiplied by
    /// <see cref="PriceFactor"/> and rounded up — the same items (and item groups) in the same order. A module that costs
    /// nothing to build costs nothing here either.</summary>
    public static List<ItemAmount> Price(ShipModuleDefinition module)
    {
        var price = new List<ItemAmount>(module.BuildCost.Count);
        foreach (var part in module.BuildCost)
        {
            price.Add(new ItemAmount(part.Item, PriceOf(part.Count)) { Group = part.Group });
        }

        return price;
    }

    /// <summary>What the garage charges in credits for fitting <paramref name="module"/> (#4233): the value of its build
    /// cost times <see cref="PriceFactor"/>, as a readable price (<see cref="MarketValues.Nice"/>) and never below 1 —
    /// 0 only for a module whose build cost has no value at all.</summary>
    public static int CreditPrice(ShipModuleDefinition module, MarketValues values)
    {
        double worth = values.Of(module.BuildCost) * PriceFactor;
        return worth <= 0 ? 0 : Math.Max(1, (int)Math.Round(MarketValues.Nice(worth), MidpointRounding.AwayFromZero));
    }

    /// <summary>One count of the price: <paramref name="count"/> × <see cref="PriceFactor"/>, rounded up (1 → 2, 3 → 5,
    /// 4 → 6). The factor 1.5 is exact in binary, so the ceiling never rounds a whole number up by mistake.</summary>
    public static int PriceOf(int count) => count <= 0 ? 0 : (int)Math.Ceiling(count * PriceFactor);

    /// <summary>Whether a player standing at (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>) is at the
    /// console on cell (<paramref name="cellX"/>, <paramref name="cellY"/>, <paramref name="cellZ"/>) — the trade machines'
    /// box (<see cref="MarketStock.MachineInReach"/>: <see cref="MarketStock.MachineReach"/> cells sideways,
    /// <see cref="MarketStock.MachineReachUp"/> up and down), so the garage feels like the supermarket's machines. Wrapped at
    /// the seams of a world of <paramref name="circumference"/> (0 or less: no wrapping).</summary>
    public static bool InReach(double x, double y, double z, int cellX, int cellY, int cellZ, int circumference)
        => MarketStock.MachineInReach(x, y, z, cellX, cellY, cellZ, circumference);

    /// <summary>Whether a ship whose footprint centre is at (<paramref name="shipX"/>, <paramref name="shipZ"/>) is parked
    /// close enough to the console on (<paramref name="consoleX"/>, <paramref name="consoleZ"/>) for the mechanic: at most
    /// <see cref="ShipRange"/> blocks away horizontally, measured the short way round the seams of a world of
    /// <paramref name="circumference"/> (0 or less: no wrapping). Height does not matter.</summary>
    public static bool ShipInRange(int consoleX, int consoleZ, double shipX, double shipZ, int circumference)
    {
        double dx = shipX - (consoleX + 0.5);
        double dz = shipZ - (consoleZ + 0.5);
        if (circumference > 0)
        {
            dx = WorldConstants.WrapDeltaX(dx, circumference);
            dz = WorldConstants.WrapDeltaZ(dz, circumference);
        }

        return dx * dx + dz * dz <= (double)ShipRange * ShipRange;
    }
}
