// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The Guardian speeder plan (#4504, an item with <c>teachesBlueprint</c>): taking it from a world container (the old SPS
/// garage's chest) teaches the blueprint once; the finder keeps the plan to hand on; using it teaches whoever does not know
/// the blueprint yet and is used up; somebody who knows it keeps the plan; a player's own storage crate teaches nothing.
/// </summary>
public sealed class GuardianSpeederPlanTests : IDisposable
{
    private const string Plan = "guardian_speeder_plan";
    private const string Blueprint = "guardian_speeder";

    private readonly string _root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "bbts_guardian_plan_" + Guid.NewGuid().ToString("N"));
    private readonly List<SqliteWorldRepository> _repos = new();
    private readonly GameContent _content = TestContent.Shared;

    public void Dispose()
    {
        _repos.ForEach(r => r.Dispose());
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            System.IO.Directory.Delete(_root, recursive: true);
        }
        catch (System.IO.IOException)
        {
            // best effort — a still-open SQLite handle on Windows
        }
    }

    private SvGameServer NewServer(string name) => GuardianSpeederTests.NewServer(_root, _repos, _content, name);

    private static void AddChest(SvGameServer server, BlocksBeyondTheStars.GameServer.PlayerSession p, string id, string kind)
    {
        var feet = p.State.Position;
        server.AddContainerForTest(new StoredContainer
        {
            Id = id,
            Planet = p.CurrentLocationId,
            Kind = kind,
            Position = new Vector3i((int)Math.Floor(feet.X) + 1, (int)Math.Floor(feet.Y), (int)Math.Floor(feet.Z)),
            Items = new List<ItemStack> { new(Plan, 1) },
        });
    }

    [Fact]
    public void ThePlan_IsAComponentThatTeachesTheGuardianSpeeder()
    {
        var plan = _content.GetItem(Plan)!;
        Assert.Equal(Blueprint, plan.TeachesBlueprint);
        Assert.Equal(ItemCategory.Component, plan.Category); // not food: no feeder, no herd, no ration takes it
        Assert.Equal(1, plan.MaxStack);
    }

    [Fact]
    public void TakingThePlanFromTheGaragesChest_TeachesTheBlueprint_AndTheFinderKeepsThePlan()
    {
        var server = NewServer("find");
        var p = server.AddLocalPlayer("Finder");
        Assert.DoesNotContain(Blueprint, p.State.UnlockedBlueprints);

        AddChest(server, p, "garage_chest", "chest");
        server.LootContainer(p.State.PlayerId, "garage_chest");

        Assert.Contains(Blueprint, p.State.UnlockedBlueprints);
        Assert.Equal(1, p.State.Inventory.CountOf(Plan));
        server.Stop();
    }

    [Fact]
    public void ASecondPlanFound_DoesNotTeachAgain()
    {
        var server = NewServer("twice");
        var p = server.AddLocalPlayer("Finder");
        AddChest(server, p, "chest_a", "chest");
        server.LootContainer(p.State.PlayerId, "chest_a");
        int unlocked = p.State.UnlockedBlueprints.Count;

        AddChest(server, p, "chest_b", "chest");
        server.LootContainer(p.State.PlayerId, "chest_b");

        Assert.Equal(unlocked, p.State.UnlockedBlueprints.Count);
        server.Stop();
    }

    [Fact]
    public void APlayersOwnCrate_TeachesNothing_ThePlanMustBeUsed()
    {
        var server = NewServer("crate");
        var p = server.AddLocalPlayer("Friend");
        AddChest(server, p, "crate_own", "crate");

        server.LootContainer(p.State.PlayerId, "crate_own");

        Assert.Equal(1, p.State.Inventory.CountOf(Plan));
        Assert.DoesNotContain(Blueprint, p.State.UnlockedBlueprints);
        server.Stop();
    }

    [Fact]
    public void UsingThePlan_TeachesAFriend_AndUsesItUp()
    {
        var server = NewServer("use");
        var p = server.AddLocalPlayer("Friend");
        p.State.Inventory.Add(Plan, 1, 1);

        server.ConsumeItem(p.State.PlayerId, Plan);

        Assert.Contains(Blueprint, p.State.UnlockedBlueprints);
        Assert.Equal(0, p.State.Inventory.CountOf(Plan));
        server.Stop();
    }

    [Fact]
    public void SomebodyWhoKnowsTheBlueprint_KeepsThePlan()
    {
        var server = NewServer("known");
        var p = server.AddLocalPlayer("Finder");
        p.State.UnlockedBlueprints.Add(Blueprint);
        p.State.Inventory.Add(Plan, 1, 1);

        server.ConsumeItem(p.State.PlayerId, Plan);

        Assert.Equal(1, p.State.Inventory.CountOf(Plan));
        server.Stop();
    }

    [Fact]
    public void TheBlueprint_StaysHiddenUntilKnown_AndOnlyThePlanTeachesIt()
    {
        var bp = _content.GetBlueprint(Blueprint)!;
        Assert.Equal("blueprint:" + Blueprint, bp.HiddenUntil);

        var teachers = new List<string>();
        foreach (var item in _content.Items.Values)
        {
            if (item.TeachesBlueprint == Blueprint)
            {
                teachers.Add(item.Key);
            }
        }

        Assert.Equal(new[] { Plan }, teachers);
    }
}
