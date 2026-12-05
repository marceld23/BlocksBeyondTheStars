// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Bio;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The tuning console under the crosshair (#4215) — E there opens the garage's screen. Decided from the aimed block's key
    /// and the server's own reach box (<see cref="TuningGarage.InReach"/>, the trade machines' box), so the prompt only shows
    /// where the server would serve the player. Unity-free, tested headless.
    /// </summary>
    public static class TuningConsoleAim
    {
        /// <summary>Whether the block <paramref name="blockKey"/> is a garage's tuning console.</summary>
        public static bool IsConsole(string? blockKey) => blockKey == TuningGarage.ConsoleBlock;

        /// <summary>Whether E works the console on the scene cell (<paramref name="cellX"/>, <paramref name="cellY"/>,
        /// <paramref name="cellZ"/>) holding <paramref name="blockKey"/> for a player at (<paramref name="x"/>, <paramref name="y"/>,
        /// <paramref name="z"/>): it is a console and the player stands within its reach (wrapped at the seams of a world of
        /// <paramref name="circumference"/>).</summary>
        public static bool Works(string? blockKey, double x, double y, double z, int cellX, int cellY, int cellZ, int circumference)
            => IsConsole(blockKey) && TuningGarage.InReach(x, y, z, cellX, cellY, cellZ, circumference);

        /// <summary>Sets <see cref="InteractFacts.TuningConsole"/> for the aimed block (see <see cref="Works"/>).</summary>
        public static void Apply(InteractFacts facts, string? blockKey, double x, double y, double z, int cellX, int cellY, int cellZ,
            int circumference)
            => facts.TuningConsole = Works(blockKey, x, y, z, cellX, cellY, cellZ, circumference);
    }

    /// <summary>Where the player's parked ship stands as far as the client can tell, for the garage's screen.</summary>
    public enum GarageShip
    {
        /// <summary>The client cannot tell (no player id yet): the Fit buttons stay on and the server answers.</summary>
        Unknown = 0,

        /// <summary>Parked on this world within <see cref="TuningGarage.ShipRange"/> of the console.</summary>
        InRange,

        /// <summary>Not parked on this world, or too far from the console: the screen says so and the buttons are off.</summary>
        Away,
    }

    /// <summary>One offer of the garage's screen: the module, what it costs here, and whether the ship already has it.</summary>
    public sealed class GarageOffer
    {
        public GarageOffer(ShipModuleDefinition module, List<ItemAmount> price, bool fitted)
        {
            Module = module;
            Price = price;
            Fitted = fitted;
        }

        /// <summary>The module offered.</summary>
        public ShipModuleDefinition Module { get; }

        /// <summary>The module's key.</summary>
        public string Key => Module.Key;

        /// <summary>The garage's price (<see cref="TuningGarage.Price"/>: the build cost × 1.5, rounded up).</summary>
        public List<ItemAmount> Price { get; }

        /// <summary>The ship carries the module already, or a higher tier that does its job — the row says "Fitted" instead
        /// of offering the button (the server would refuse it).</summary>
        public bool Fitted { get; }
    }

    /// <summary>
    /// The garage's screen (#4215), Unity-free: the console's four offers with their price and fitted state, where the ship
    /// stands, and how many of a price item the player holds. Everything comes from the shared rules the server decides by
    /// (<see cref="TuningGarage"/>) — the screen shows what the server will accept, and the server still checks every fit.
    /// </summary>
    public static class TuningGarageScreen
    {
        /// <summary>The console's offers on the scene cell (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>) in
        /// key order (<see cref="TuningGarage.OffersForSceneCell"/>), each priced (<see cref="TuningGarage.Price"/>) and marked
        /// fitted by the ship's module list <paramref name="fittedModules"/> (null: nothing known, nothing marked).</summary>
        public static List<GarageOffer> Offers(GameContent content, int x, int y, int z, int circumference, string[]? fittedModules)
        {
            var offers = new List<GarageOffer>(TuningGarage.OffersPerConsole);
            foreach (string key in TuningGarage.OffersForSceneCell(content.ShipModules.Values, x, y, z, circumference))
            {
                var module = content.GetShipModule(key);
                if (module != null)
                {
                    offers.Add(new GarageOffer(module, TuningGarage.Price(module), IsFitted(content, key, fittedModules)));
                }
            }

            return offers;
        }

        /// <summary>Whether a ship carrying <paramref name="fittedModules"/> needs no <paramref name="moduleKey"/>: it carries it,
        /// or a fitted module replaces it (<see cref="ShipModuleDefinition.Replaces"/>, a higher tier) — the server's refusal rule
        /// for both the workshop and the garage ("already fitted" / "superseded").</summary>
        public static bool IsFitted(GameContent content, string moduleKey, string[]? fittedModules)
        {
            if (fittedModules == null || string.IsNullOrEmpty(moduleKey))
            {
                return false;
            }

            foreach (string fitted in fittedModules)
            {
                if (fitted == moduleKey || content.GetShipModule(fitted)?.Replaces.Contains(moduleKey) == true)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The footprint centre of a parked ship whose structure has its origin at (<paramref name="originX"/>,
        /// <paramref name="originZ"/>) and is <paramref name="width"/> × <paramref name="length"/> — the server's own point for
        /// the range check.</summary>
        public static (double X, double Z) ShipCentre(int originX, int originZ, int width, int length)
            => (originX + (width / 2.0), originZ + (length / 2.0));

        /// <summary>Where the ship stands for the console on (<paramref name="consoleX"/>, <paramref name="consoleZ"/>):
        /// <see cref="GarageShip.Unknown"/> while the client knows no player id, <see cref="GarageShip.Away"/> when the player's
        /// ship is not parked on this world (<paramref name="shipFound"/> false) or stands beyond
        /// <see cref="TuningGarage.ShipRange"/>, else <see cref="GarageShip.InRange"/>.</summary>
        public static GarageShip ShipState(bool playerKnown, bool shipFound, double shipX, double shipZ, int consoleX, int consoleZ,
            int circumference)
        {
            if (!playerKnown)
            {
                return GarageShip.Unknown;
            }

            return shipFound && TuningGarage.ShipInRange(consoleX, consoleZ, shipX, shipZ, circumference) ? GarageShip.InRange : GarageShip.Away;
        }

        /// <summary>Whether a row's Fit button works: the module is not fitted yet and the ship is not known to be away. The
        /// materials are not asked — on foot the client does not see the ship's hold, which pays too; the server decides.</summary>
        public static bool CanFit(GarageOffer offer, GarageShip ship) => offer != null && !offer.Fitted && ship != GarageShip.Away;

        /// <summary>How many of a price item the player holds in <paramref name="personal"/> (the backpack) and
        /// <paramref name="cargo"/> (the ship's hold, when the client knows it — aboard; on foot the server sends none) — a group
        /// ingredient counts every member of its group. Worn gear never pays (the server's pool leaves it out).</summary>
        public static int Have(GameContent content, ItemAmount need, NetItemStack[]? personal, NetItemStack[]? cargo)
        {
            int n = CountIn(personal, need.Item) + CountIn(cargo, need.Item);
            foreach (string member in content.GroupMembersOf(need))
            {
                if (member != need.Item)
                {
                    n += CountIn(personal, member) + CountIn(cargo, member);
                }
            }

            return n;
        }

        private static int CountIn(NetItemStack[]? stacks, string item)
        {
            int n = 0;
            if (stacks == null)
            {
                return n;
            }

            foreach (var s in stacks)
            {
                if (s != null && (s.Item == item || ItemMods.IsChangedVariant(s.Item, item)))
                {
                    n += s.Count;
                }
            }

            return n;
        }
    }
}
