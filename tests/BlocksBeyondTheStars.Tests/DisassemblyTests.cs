// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// Gear disassembly: at a workshop, a crafted item can be dismantled back into a portion of its
/// recipe components (partial recovery). Raw/un-craftable items can't be disassembled, and a
/// workshop is required.
/// </summary>
public sealed class DisassemblyTests : IDisposable
{
    private readonly string _root;
    private readonly GameContent _content;

    public DisassemblyTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "bbts_disasm_" + Guid.NewGuid().ToString("N"));
        _content = TestContent.Shared;
    }

    private SvGameServer Started(out SqliteWorldRepository repo)
    {
        repo = new SqliteWorldRepository(new SaveGamePaths(_root, "disasm"));
        var st = new LoopbackServerTransport(new LoopbackLink());
        var config = new ServerConfig
        {
            WorldName = "disasm",
            Seed = 2,
            StartPlanet = "rocky",
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
        };
        var server = new SvGameServer(config, _content, st, repo);
        server.Start();
        return server;
    }

    [Fact]
    public void Disassemble_RecoversPortionOfComponents_AtWorkshop()
    {
        var server = Started(out var repo);
        using (repo)
        {
            // The starter ship has a workshop module; AddLocalPlayer is aboard by default.
            var p = server.AddLocalPlayer("Tinker");
            p.State.Inventory.Remove("machete", p.State.Inventory.CountOf("machete")); // drop the starter melee weapon for a deterministic count
            p.State.Inventory.Add("machete", 1, 1); // recipe: iron_plate x3 + carbon x2 -> machete

            server.Disassemble("Tinker", "machete");

            Assert.Equal(0, p.State.Inventory.CountOf("machete"));         // consumed
            Assert.True(p.State.Inventory.CountOf("iron_plate") >= 1);     // ~half of 3 recovered
            Assert.True(p.State.Inventory.CountOf("carbon") >= 1);         // ~half of 2 recovered
        }
    }

    [Fact]
    public void Disassemble_RejectsRawMaterial()
    {
        var server = Started(out var repo);
        using (repo)
        {
            var p = server.AddLocalPlayer("Tinker");
            p.State.Inventory.Add("iron_ore", 3, 99); // no recipe produces iron_ore

            server.Disassemble("Tinker", "iron_ore");

            Assert.Equal(3, p.State.Inventory.CountOf("iron_ore")); // unchanged
        }
    }

    [Theory]
    [InlineData("carbon")] // campfire char_wood outputs carbon — a mined/harvested drop, not a built item
    [InlineData("salt")]   // campfire boil_salt outputs salt
    public void Disassemble_RefusesCampfireOutputs_RawDropsStayRaw(string itemKey)
    {
        // #1298: cooking / rendering recipes must not make raw drops look "disassemblable" (carbon → wood at
        // any workbench). The item stays put and nothing is refunded.
        var server = Started(out var repo);
        using (repo)
        {
            var p = server.AddLocalPlayer("Tinker");
            p.State.Inventory.Remove(itemKey, p.State.Inventory.CountOf(itemKey));
            p.State.Inventory.Remove("wood_log", p.State.Inventory.CountOf("wood_log"));
            p.State.Inventory.Remove("water", p.State.Inventory.CountOf("water"));
            p.State.Inventory.Add(itemKey, 2, 99);

            server.Disassemble("Tinker", itemKey);

            Assert.Equal(2, p.State.Inventory.CountOf(itemKey));
            Assert.Equal(0, p.State.Inventory.CountOf("wood_log"));
            Assert.Equal(0, p.State.Inventory.CountOf("water"));
        }
    }

    /// <summary>#4827: the cheaper recipes open no loop — a drill gives back at most half of what it takes today, and an ingot
    /// (three ore make two) gives nothing.</summary>
    [Fact]
    public void Disassemble_AfterTheCheaperRecipes_NeverGivesBackMoreThanHalf()
    {
        var server = Started(out var repo);
        using (repo)
        {
            var p = server.AddLocalPlayer("Tinker");
            for (int i = 0; i < p.State.Inventory.SlotCount; i++)
            {
                p.State.Inventory.SetSlot(i, null);
            }

            p.State.Inventory.Add("titanium_drill", 1, 1);
            server.Disassemble("Tinker", "titanium_drill");
            Assert.Equal(0, p.State.Inventory.CountOf("titanium_drill"));
            foreach (var input in _content.Recipes["titanium_drill"].Inputs)
            {
                Assert.Equal(input.Count / 2, p.State.Inventory.CountOf(input.Item));
            }

            p.State.Inventory.Add("iron_ingot", 2, 99);
            server.Disassemble("Tinker", "iron_ingot");
            Assert.Equal(2, p.State.Inventory.CountOf("iron_ingot"));
            Assert.Equal(0, p.State.Inventory.CountOf("iron_ore"));
        }
    }

    [Theory]
    [InlineData("berries")]         // wash_berries (detoxifier, x2 out): every input floors to 0 at 50 % recovery
    [InlineData("mushroom_skewer")] // campfire recipe — excluded from the producer scan altogether
    public void Disassemble_WithNothingToSalvage_KeepsTheItem(string itemKey)
    {
        // #1298: before, the item was consumed and the player got nothing back.
        var server = Started(out var repo);
        using (repo)
        {
            var p = server.AddLocalPlayer("Tinker");
            p.State.Inventory.Remove(itemKey, p.State.Inventory.CountOf(itemKey));
            p.State.Inventory.Add(itemKey, 1, 99);
            int before = p.State.Inventory.Slots.Sum(s => s?.Count ?? 0);

            server.Disassemble("Tinker", itemKey);

            Assert.Equal(1, p.State.Inventory.CountOf(itemKey));
            Assert.Equal(before, p.State.Inventory.Slots.Sum(s => s?.Count ?? 0)); // and nothing appeared either
        }
    }

    [Fact]
    public void Disassemble_RequiresAWorkshop()
    {
        var server = Started(out var repo);
        using (repo)
        {
            var p = server.AddLocalPlayer("Tinker");
            p.State.AboardShip = false; // no workshop reachable outside the ship
            p.State.Inventory.Remove("machete", p.State.Inventory.CountOf("machete")); // drop the starter melee weapon for a deterministic count
            p.State.Inventory.Add("machete", 1, 1);

            server.Disassemble("Tinker", "machete");

            Assert.Equal(1, p.State.Inventory.CountOf("machete")); // not dismantled
        }
    }

    public void Dispose()
    {
        try
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
        }
        catch { }
    }
}
