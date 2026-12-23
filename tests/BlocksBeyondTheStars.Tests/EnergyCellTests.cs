// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Networking.Transport;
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
/// Energy cells recharge the suit (#4574): the held cell is used up and fills the suit by its <c>consumeEnergy</c>, up to
/// what the suit holds; a full suit refuses it and keeps it. The cells stay the crafting parts they were.
/// </summary>
public sealed class EnergyCellTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_cells_" + Guid.NewGuid().ToString("N"));
    private readonly GameContent _content = TestContent.Shared;
    private readonly RecordingTransport _transport = new();

    public void Dispose()
    {
        _transport.Dispose();
        try { Directory.Delete(_root, recursive: true); } catch { /* best effort */ }
    }

    private SvGameServer Started(out SqliteWorldRepository repo)
    {
        repo = new SqliteWorldRepository(new SaveGamePaths(_root, "cells"));
        var server = new SvGameServer(new ServerConfig
        {
            WorldName = "cells",
            Seed = 99,
            StartPlanet = "rocky",
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
        }, _content, _transport, repo);
        server.Start();
        return server;
    }

    private static PlayerState OnFoot(SvGameServer server, float energy, params string[] pocket)
    {
        var p = server.AddLocalPlayer("Miner").State;
        for (int i = 0; i < p.Inventory.SlotCount; i++)
        {
            p.Inventory.SetSlot(i, null);
        }

        foreach (string item in pocket)
        {
            p.Inventory.Add(item, 2, 50);
        }

        p.AboardShip = false;
        p.Position = new Vector3f(0, 64, 0);
        p.SuitEnergy = energy;
        return p;
    }

    private string? LastRejection() => _transport.Sent.Select(s => s.Msg).OfType<ActionRejected>().LastOrDefault()?.Reason;

    [Fact]
    public void ACell_IsUsedUp_AndFillsTheSuit_UpToWhatItHolds()
    {
        var server = Started(out var repo);
        using (repo)
        {
            var p = OnFoot(server, energy: 10f, "energy_cell_1", "power_cell");

            server.ConsumeItem("Miner", "energy_cell_1");
            Assert.Equal(60f, p.SuitEnergy);
            Assert.Equal(1, p.Inventory.CountOf("energy_cell_1"));

            server.ConsumeItem("Miner", "energy_cell_1");
            Assert.Equal(100f, p.SuitEnergy); // not above the suit's own
            Assert.Equal(0, p.Inventory.CountOf("energy_cell_1"));

            // The power cell fills every suit, also one with the battery.
            p.Equipment.SetSlot((int)EquipSlot.Module1, new ItemStack("suit_battery", 1));
            p.SuitEnergy = 0f;
            server.ConsumeItem("Miner", "power_cell");
            Assert.Equal(150f, p.SuitEnergy);
            Assert.Equal(1, p.Inventory.CountOf("power_cell"));
            Assert.Null(LastRejection());
        }
    }

    [Fact]
    public void AFullSuit_KeepsTheCell_AndSaysWhy()
    {
        var server = Started(out var repo);
        using (repo)
        {
            var p = OnFoot(server, energy: 100f, "energy_cell_1");
            float hunger = p.Hunger;

            server.ConsumeItem("Miner", "energy_cell_1");

            Assert.Equal(2, p.Inventory.CountOf("energy_cell_1"));
            Assert.Equal("@srv.misc.energy_full", LastRejection());
            Assert.Equal(hunger, p.Hunger);

            p.SuitEnergy = 0f;
            server.ConsumeItem("Miner", "power_cell"); // none in the pack
            Assert.Equal(0f, p.SuitEnergy);
            Assert.Equal("@srv.misc.no_item", LastRejection());
        }
    }

    [Fact]
    public void TheCells_StayCraftingParts_AndAreTheOnlyOnes()
    {
        var cells = _content.Items.Values.Where(ConsumableRules.IsEnergyCell).ToList();
        Assert.Equal(new[] { "energy_cell_1", "power_cell" }, cells.Select(c => c.Key).OrderBy(k => k, StringComparer.Ordinal));
        Assert.All(cells, c => Assert.Equal(ItemCategory.Component, c.Category));
        Assert.All(cells, c => Assert.True(ConsumableRules.IsUsedFromTheHand(c)));
        Assert.All(cells, c => Assert.Equal(ConsumableRules.RechargeCue, ConsumableRules.CueFor(c)));
        Assert.False(ConsumableRules.IsUsedFromTheHand(_content.GetItem("iron_plate")));
        Assert.False(ConsumableRules.IsUsedFromTheHand(null));
        Assert.Equal(ConsumableRules.EatCue, ConsumableRules.CueFor(_content.GetItem("berries")));
        Assert.True(_content.GetItem("power_cell")!.ConsumeEnergy >= SuitEquipment.MaxSuitEnergy(_content.Items.Values, _ => true),
            "the power cell's text promises a full suit, whatever is worn");
    }

    /// <summary>The descriptions say how much a cell gives and which control uses it, in every language.</summary>
    [Fact]
    public void TheTexts_NameTheControl_AndTheRightNumber()
    {
        string energy = _content.GetItem("energy_cell_1")!.ConsumeEnergy.ToString("0", System.Globalization.CultureInfo.InvariantCulture);
        foreach (string code in new[] { "de", "en", "es", "fr", "it", "ja", "ko", "nl", "pl", "pt", "ru", "tr", "uk", "zh" })
        {
            var texts = TestLocales.Load(code);
            Assert.Contains(energy, texts["item.energy_cell_1.desc"]);
            Assert.Contains("{key:Place}", texts["item.energy_cell_1.desc"]);
            Assert.Contains("{key:Place}", texts["item.power_cell.desc"]);
            Assert.Contains("{key:Place}", texts["vega.hint.energy_cell"]);
            Assert.Contains("{0}", texts["vega.hint.energy_cell"]);
            Assert.False(string.IsNullOrWhiteSpace(texts["srv.misc.energy_full"]), code);
        }
    }

    [Theory]
    [InlineData(-1f, "", true)]
    [InlineData(float.NaN, "", true)]
    [InlineData(20f, "stone", true)]
    [InlineData(20f, "", false)]
    [InlineData(0f, "stone", false)]
    public void Validation_RefusesACellThatCouldNotBeUsed(float energy, string placesBlock, bool wrong)
    {
        var problems = new List<string>();
        ConsumableRules.Validate(new ItemDefinition { Key = "x", Category = ItemCategory.Component, ConsumeEnergy = energy, PlacesBlock = placesBlock }, problems);
        Assert.Equal(wrong, problems.Count > 0);
    }
}
