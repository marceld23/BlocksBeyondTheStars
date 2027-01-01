// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>#4918: what the grav boots do on the server — the fall they take, and VEGA's line on the first pair.</summary>
public sealed class GravBootsServerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_gravboots_" + Guid.NewGuid().ToString("N"));
    private readonly GameContent _content = TestContent.Shared;
    private readonly SqliteWorldRepository _repo;
    private readonly SvGameServer _server;

    public GravBootsServerTests()
    {
        _repo = new SqliteWorldRepository(new SaveGamePaths(_root, "boots"));
        var config = new ServerConfig
        {
            WorldName = "boots",
            Seed = 7,
            StartPlanet = "rocky",
            AutoSaveIntervalMinutes = 9999,
            ViewDistanceChunks = 1,
            PlaceStarterShip = false,
        };
        _server = new SvGameServer(config, _content, new RecordingTransport(), _repo);
        _server.Start();
        _server.SetGravityFactorForTest(1f);
    }

    public void Dispose()
    {
        _repo.Dispose();
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // a locked temp folder is no test failure
        }
    }

    /// <summary>The health a fall of so many blocks at 1 g costs somebody who wears only these boots.</summary>
    private float Cost(string name, string? boots, float blocks)
    {
        var p = _server.AddLocalPlayer(name).State;
        if (boots != null)
        {
            p.Equipment.SetSlot((int)EquipSlot.Feet, new ItemStack(boots, 1));
        }

        p.Health = 100f;
        _server.FallDamageForTest(name, GravBootRules.SpeedFor(blocks, 1f));
        return 100f - p.Health;
    }

    [Theory]
    [InlineData(20f, 3.2f, 16.1f)]
    [InlineData(40f, 5.9f, 29.3f)]
    [InlineData(80f, 9.6f, 47.9f)]
    public void ADeepFall_CostsTheWearerAlmostNothing(float blocks, float planned, float atThreeQuarters)
    {
        // The plan's numbers leave out the boots' own little armour, which takes a share of what is left.
        float cost = Cost("Wearer", "grav_boots", blocks);
        float armour = 1f - _content.GetItem("grav_boots")!.ArmorResistance;
        Assert.Equal(planned * armour, cost, 0.1f);
        Assert.True(cost < atThreeQuarters / 4f);
        Assert.True(Cost("Springs", "spring_boots", blocks) > atThreeQuarters, "the spring boots stay as they were");
    }

    [Fact]
    public void InTheBackpack_TheyDoNothing()
    {
        float bare = Cost("Bare", null, 20f);
        var p = _server.AddLocalPlayer("Packed").State;
        p.Inventory.Add("grav_boots", 1, 1);
        p.Health = 100f;
        _server.FallDamageForTest("Packed", GravBootRules.SpeedFor(20f, 1f));
        Assert.Equal(bare, 100f - p.Health, 2);
        Assert.InRange(bare, 60f, 68f);
    }

    [Fact]
    public void OnlyASingleBetterPiece_PassesThreeQuarters()
    {
        var items = _content.Items.Values;
        Assert.Equal(0.95f, SuitEquipment.FallProtection(items, k => k == "grav_boots"), 3);
        Assert.Equal(0.95f, SuitEquipment.FallProtection(items, k => k is "grav_boots" or "boots" or "titan_boots", extra: 0.5f), 3);
        Assert.Equal(0.75f, SuitEquipment.FallProtection(items, k => k is "spring_boots" or "boots" or "titan_boots"), 3);
        Assert.Equal(0.75f, SuitEquipment.FallProtection(items, k => k == "spring_boots", extra: 0.6f), 3); // a feather-fall preparation
        Assert.Equal(0.6f, SuitEquipment.FallProtection(items, _ => false, extra: 0.6f), 3);

        // Nothing else in the game may go past it.
        Assert.Equal(new[] { "grav_boots" }, items.Where(i => i.FallProtection > SuitEquipment.MaxFallProtection).Select(i => i.Key));
        Assert.Equal(new[] { "grav_boots" }, items.Where(i => i.GravBoots != null).Select(i => i.Key));
    }

    [Fact]
    public void Vega_TellsHowTheyWork_OnTheFirstPairOnly()
    {
        var p = _server.AddLocalPlayer("Hopper").State;
        p.Inventory.Add("spring_boots", 1, 1);
        Wear(p, "spring_boots");
        Assert.DoesNotContain("vega:hint:grav_boots", p.Milestones);

        p.Inventory.Add("grav_boots", 1, 1);
        Wear(p, "grav_boots");
        Assert.Single(p.Milestones, m => m == "vega:hint:grav_boots");

        _server.UnequipItemForTest("Hopper", (int)EquipSlot.Feet);
        Wear(p, "grav_boots");
        Assert.Single(p.Milestones, m => m == "vega:hint:grav_boots");
    }

    private void Wear(PlayerState p, string item)
    {
        int slot = Enumerable.Range(0, p.Inventory.SlotCount).First(i => p.Inventory.Slots[i] is { IsEmpty: false } s && s.Item == item);
        _server.EquipItemForTest("Hopper", slot);
        Assert.Equal(item, p.Equipment.Slots[(int)EquipSlot.Feet]!.Item);
    }

    [Fact]
    public void WornGravBoots_ReadsOnlyTheWornKeys()
    {
        Assert.NotNull(SuitEquipment.WornGravBoots(new[] { null, "helmet", "grav_boots" }, _content.GetItem));
        Assert.Null(SuitEquipment.WornGravBoots(new[] { null, "", "spring_boots", "no_such_item" }, _content.GetItem));
    }

    [Fact]
    public void TheNumbers_AreThePlansOnes()
    {
        GravBootsProperties b = _content.GetItem("grav_boots")!.GravBoots!;
        Assert.Equal((2f, 8f, 0.4f, 4f, 9f, 10f), (b.Lift, b.JumpLimit, b.BounceShare, b.BounceFrom, b.Push, b.BounceLimit));
    }
}
