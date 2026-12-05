// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The tuning garage on the server (#4214, paid in credits since #4233): a player on foot beside a
/// <see cref="TuningGarage.ConsoleBlock"/> sends the ordinary <see cref="BuildShipModuleIntent"/> (through the real dispatch)
/// and has one of the console's offered modules fitted to their parked ship — no blueprint, no workshop, for
/// <see cref="TuningGarage.CreditPrice"/> credits from the wallet; the backpack and the hold keep every material. Aboard, or
/// on foot without a console, the workshop path answers exactly as before.
/// </summary>
public sealed class TuningGarageServerTests : IDisposable
{
    private const float Sky = 200f; // open air: the console and the player float where nothing else stands

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_tuninggarage_" + Guid.NewGuid().ToString("N"));
    private readonly List<SqliteWorldRepository> _repos = new();

    private sealed class Garage
    {
        public required SvGameServer Server { get; init; }
        public required RecordingTransport Transport { get; init; }
        public required PlayerSession Pilot { get; init; }
        public required GameContent Content { get; init; }
        public Vector3i Console { get; set; }

        public List<string> Offers => TuningGarage.Offers(Content.ShipModules.Values, Console.X, Console.Y, Console.Z);

        public string NotOffered => Content.ShipModules.Values.Where(m => m.Tuning).Select(m => m.Key).OrderBy(k => k, StringComparer.Ordinal)
            .First(k => !Offers.Contains(k));

        public List<string> Refusals => Transport.To<ActionRejected>(Pilot).Where(r => r.Action == "build_module").Select(r => r.Reason).ToList();

        public int Credits
        {
            get => Server.CreditsForTest(Pilot.State.PlayerId);
            set => Server.SetCreditsForTest(Pilot.State.PlayerId, value);
        }

        public int PriceOf(string module) => TuningGarage.CreditPrice(Content.GetShipModule(module)!, Content.MarketValues);

        public void Ask(string moduleKey)
        {
            Transport.Sent.Clear();
            Server.HandlePayloadForTest(Pilot.ConnectionId, NetCodec.Encode(new BuildShipModuleIntent { ModuleKey = moduleKey }));
        }

        public void Give(IEnumerable<ItemAmount> items)
        {
            foreach (var part in items)
            {
                Assert.Equal(0, Pilot.State.Inventory.Add(part.Item, part.Count, Content.MaxStackOf(part.Item)));
            }
        }
    }

    private Garage NewGarage(string name, bool parkShip = true, int consoleOffsetX = 24, GameContent? content = null)
    {
        content ??= ContentLoader.LoadFromDirectory(TestPaths.DataDir());
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        _repos.Add(repo);
        var transport = new RecordingTransport();
        var config = new ServerConfig
        {
            WorldName = name,
            Seed = 21,
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = parkShip,
            PlaceSettlements = false,
            PlaceLodges = false,
        };
        var server = new SvGameServer(config, content, transport, repo);
        server.Start();
        var pilot = server.AddLocalPlayer("Pilot");

        // A ship without its workshop and without any tuning module (the starter may come with one), with an empty hold; a
        // pilot without blueprints, with an empty backpack and an empty wallet.
        server.Ship.Modules.Remove("workshop");
        server.Ship.Modules.RemoveAll(m => content.GetShipModule(m)?.Tuning == true);
        EmptyOut(server.Ship.Cargo);
        EmptyOut(pilot.State.Inventory);
        pilot.State.UnlockedBlueprints.Clear();
        pilot.State.InstantBuild = false;

        var origin = parkShip ? server.ShipOriginOf("Pilot") : new Vector3i(100, 0, 100);
        var cell = new Vector3i(origin.X + consoleOffsetX, (int)Sky, origin.Z);
        server.World.SetBlock(cell, content.GetBlock(TuningGarage.ConsoleBlock)!.NumericId);
        pilot.State.AboardShip = false;
        pilot.State.Position = new Vector3f(cell.X - 1.5f, Sky, cell.Z + 0.5f);

        var garage = new Garage { Server = server, Transport = transport, Pilot = pilot, Content = content };
        garage.Console = server.TuningConsoleForTest("Pilot") ?? throw new InvalidOperationException("no console in reach");
        garage.Credits = 0;
        return garage;
    }

    private static void EmptyOut(Inventory inventory)
    {
        for (int i = 0; i < inventory.SlotCount; i++)
        {
            inventory.SetSlot(i, null);
        }
    }

    private static int Holding(Garage g, string item) => g.Pilot.State.Inventory.CountOf(item) + g.Server.Ship.Cargo.CountOf(item);

    // ---------------- the garage path ----------------

    [Fact]
    public void OnFoot_AtTheConsole_AnOfferedModule_IsFitted_WithoutBlueprintOrWorkshop_ForTheCreditPrice()
    {
        var g = NewGarage("fit");
        string module = g.Offers[0];
        var def = g.Content.GetShipModule(module)!;
        int price = g.PriceOf(module);
        Assert.True(price > 0);
        g.Credits = price + 7;
        g.Give(def.BuildCost); // the materials stay: the mechanic is paid in credits
        g.Give(new[] { new ItemAmount("stone", 5) });

        g.Ask(module);

        Assert.Empty(g.Refusals);
        Assert.Contains(module, g.Server.Ship.Modules);
        Assert.False(g.Server.Ship.HasModule("workshop"));
        Assert.DoesNotContain(def.RequiredBlueprint!, g.Pilot.State.UnlockedBlueprints);
        Assert.Equal(7, g.Credits); // exactly the price
        Assert.All(def.BuildCost, part => Assert.Equal(part.Count, Holding(g, part.Item)));
        Assert.Equal(5, g.Pilot.State.Inventory.CountOf("stone"));
        Assert.Contains(g.Transport.TextsTo(g.Pilot), text => text.StartsWith("The mechanic fitted your ship with:", StringComparison.Ordinal));
        Assert.Equal(7, g.Transport.To<InventoryUpdate>(g.Pilot).Last().Credits); // the wallet rides in the inventory update
    }

    [Fact]
    public void TheCreditPrice_IsHalfAgainTheValueOfTheBuildCost()
    {
        var g = NewGarage("price");
        foreach (string module in g.Offers)
        {
            var def = g.Content.GetShipModule(module)!;
            double worth = g.Content.MarketValues.Of(def.BuildCost);
            Assert.True(worth > 0, module);
            int expected = Math.Max(1, (int)Math.Round(MarketValues.Nice(worth * TuningGarage.PriceFactor), MidpointRounding.AwayFromZero));
            Assert.Equal(expected, g.PriceOf(module));
        }
    }

    [Fact]
    public void AModuleThisConsoleDoesNotOffer_IsRefused_AndNothingIsTaken()
    {
        var g = NewGarage("not_offered");
        string module = g.NotOffered;
        g.Credits = g.PriceOf(module);

        g.Ask(module);
        Assert.Equal(new[] { "@srv.garage.not_offered" }, g.Refusals);

        g.Ask("refinery"); // a module no garage fits at all
        Assert.Equal(new[] { "@srv.garage.not_offered" }, g.Refusals);

        Assert.DoesNotContain(module, g.Server.Ship.Modules);
        Assert.Equal(g.PriceOf(module), g.Credits);
    }

    [Fact]
    public void AShipParkedTooFarAway_OrNotOnThisWorld_IsRefused()
    {
        var far = NewGarage("far", consoleOffsetX: 320);
        var centre = far.Server.ParkedShipCentreForTest("Pilot")!.Value;
        Assert.False(TuningGarage.ShipInRange(far.Console.X, far.Console.Z, centre.X, centre.Z, far.Server.World.Circumference));
        string module = far.Offers[0];
        far.Credits = far.PriceOf(module);
        far.Ask(module);
        Assert.Equal(new[] { "@srv.garage.ship_away" }, far.Refusals);
        Assert.DoesNotContain(module, far.Server.Ship.Modules);
        Assert.Equal(far.PriceOf(module), far.Credits);

        var near = NewGarage("near", consoleOffsetX: 200); // well inside the 256 blocks
        var nearCentre = near.Server.ParkedShipCentreForTest("Pilot")!.Value;
        Assert.True(TuningGarage.ShipInRange(near.Console.X, near.Console.Z, nearCentre.X, nearCentre.Z, near.Server.World.Circumference));
        near.Credits = near.PriceOf(near.Offers[0]);
        near.Ask(near.Offers[0]);
        Assert.Empty(near.Refusals);

        var away = NewGarage("away", parkShip: false); // the ship is in no landed record of this world
        Assert.Null(away.Server.ParkedShipCentreForTest("Pilot"));
        away.Credits = away.PriceOf(away.Offers[0]);
        away.Ask(away.Offers[0]);
        Assert.Equal(new[] { "@srv.garage.ship_away" }, away.Refusals);
        Assert.DoesNotContain(away.Offers[0], away.Server.Ship.Modules);
    }

    [Fact]
    public void AModuleAlreadyFitted_IsRefused_AndNothingIsTaken()
    {
        var g = NewGarage("already");
        string module = g.Offers[2];
        g.Server.Ship.Modules.Add(module);
        g.Credits = g.PriceOf(module);

        g.Ask(module);

        Assert.Equal(new[] { "@srv.module.already" }, g.Refusals);
        Assert.Equal(1, g.Server.Ship.Modules.Count(m => m == module));
        Assert.Equal(g.PriceOf(module), g.Credits);
    }

    [Fact]
    public void TooFewCredits_IsRefused_AndNothingIsTaken_EvenWithTheMaterialsInTheBackpack()
    {
        var g = NewGarage("poor");
        string module = g.Offers[3];
        var def = g.Content.GetShipModule(module)!;
        g.Credits = g.PriceOf(module) - 1;
        g.Give(def.BuildCost); // materials never pay the mechanic

        g.Ask(module);

        Assert.Equal(new[] { "@srv.garage.no_credits" }, g.Refusals);
        Assert.DoesNotContain(module, g.Server.Ship.Modules);
        Assert.Equal(g.PriceOf(module) - 1, g.Credits);
        Assert.All(def.BuildCost, part => Assert.Equal(part.Count, Holding(g, part.Item)));
    }

    [Fact]
    public void InstantBuild_FitsForFree()
    {
        var g = NewGarage("instant");
        g.Pilot.State.InstantBuild = true;
        string module = g.Offers[0];

        g.Ask(module);

        Assert.Empty(g.Refusals);
        Assert.Contains(module, g.Server.Ship.Modules);
        Assert.Equal(0, g.Credits);
    }

    [Fact]
    public void AHigherTier_ReplacesAndSalvagesTheLowerOne_AndTheLowerOneIsThenSuperseded()
    {
        // No tuning module is in an upgrade chain today; the test gives one of the console's offers a lower tier (another
        // offer) on its own content copy, so the garage's replace + salvage is held to the workshop path's rule.
        var content = ContentLoader.LoadFromDirectory(TestPaths.DataDir());
        var probe = NewGarage("tiers_probe");
        string higher = probe.Offers[0];
        string lower = probe.Offers[1];
        content.GetShipModule(higher)!.Replaces.Add(lower);
        var g = NewGarage("tiers", content: content);
        Assert.Equal(probe.Offers, g.Offers);

        var lowerDef = content.GetShipModule(lower)!;
        g.Credits = g.PriceOf(lower) + g.PriceOf(higher);
        g.Ask(lower);
        Assert.Contains(lower, g.Server.Ship.Modules);

        g.Ask(higher);
        Assert.Empty(g.Refusals);
        Assert.Contains(higher, g.Server.Ship.Modules);
        Assert.DoesNotContain(lower, g.Server.Ship.Modules);
        Assert.Equal(0, g.Credits);
        foreach (var part in lowerDef.BuildCost) // half of the lower tier's BUILD cost comes back, rounded down
        {
            Assert.Equal((int)Math.Floor(part.Count * 0.5), Holding(g, part.Item));
        }

        g.Ask(lower);
        Assert.Equal(new[] { "@srv.module.superseded" }, g.Refusals);
        Assert.DoesNotContain(lower, g.Server.Ship.Modules);
    }

    [Fact]
    public void OfSeveralConsolesInReach_TheNearestOneServes()
    {
        var g = NewGarage("two");
        var feet = g.Pilot.State.Position;
        var farther = new Vector3i((int)Math.Floor(feet.X) - 3, (int)Sky, (int)Math.Floor(feet.Z));
        g.Server.World.SetBlock(farther, g.Content.GetBlock(TuningGarage.ConsoleBlock)!.NumericId);

        Assert.Equal(g.Console, g.Server.TuningConsoleForTest("Pilot")); // the one 1.5 cells away, not the one three away
    }

    // ---------------- the old paths stay as they were ----------------

    [Fact]
    public void Aboard_TheWorkshopPathIsUnchanged_TheBlueprintIsStillNeeded()
    {
        var g = NewGarage("aboard");
        string module = g.Offers[0];
        g.Server.Ship.Modules.Add("workshop");
        g.Pilot.State.AboardShip = true;
        g.Credits = g.PriceOf(module);
        g.Give(g.Content.GetShipModule(module)!.BuildCost);

        g.Ask(module);

        Assert.Equal(new[] { "@srv.craft.blueprint_locked" }, g.Refusals);
        Assert.DoesNotContain(module, g.Server.Ship.Modules);
        Assert.Equal(g.PriceOf(module), g.Credits);
    }

    [Fact]
    public void OnFoot_WithoutAConsoleInReach_TheOldRefusalsAreUnchanged()
    {
        var g = NewGarage("no_console");
        g.Server.World.SetBlock(g.Console, BlocksBeyondTheStars.Shared.Primitives.BlockId.Air);
        Assert.Null(g.Server.TuningConsoleForTest("Pilot"));
        string module = g.Offers[0];
        g.Credits = g.PriceOf(module);

        g.Ask(module);
        Assert.Equal(new[] { "@srv.module.aboard" }, g.Refusals);

        g.Ask("no_such_module");
        Assert.Equal(new[] { "@srv.module.unknown" }, g.Refusals);

        g.Server.Ship.Modules.Add(module); // the old order: "already" comes before "aboard"
        g.Ask(module);
        Assert.Equal(new[] { "@srv.module.already" }, g.Refusals);
    }

    public void Dispose()
    {
        foreach (var repo in _repos)
        {
            repo.Dispose();
        }

        try
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }
        catch (IOException)
        {
            // a locked file on Windows — the temp folder is cleaned up later
        }
    }
}
