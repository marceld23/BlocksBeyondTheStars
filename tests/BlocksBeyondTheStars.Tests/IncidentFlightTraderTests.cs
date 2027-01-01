// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4156 / #4157 — the held trader in flight: lost cargo (three crates that carry exactly the definition's goods, handed back
/// all at once for the finder's reward) and the breakdown (exactly one energy cell, once). Coming close without everything
/// takes nothing; ending sends the trader away and takes the leftover crates with it.
/// </summary>
public sealed class IncidentFlightTraderTests
{
    private static (IncidentTestWorld W, PlayerSession S, string Id) Started(string name, string key)
    {
        var w = new IncidentTestWorld(name);
        var s = w.OnFoot("Ada");
        w.Fly(s);
        string? id = w.Server.StartIncidentForTest(s, key);
        Assert.NotNull(id);
        return (w, s, id!);
    }

    private static SpaceInstance Flight(IncidentTestWorld w, PlayerSession s) => w.Server.FlightInstanceForTest(s)!;

    /// <summary>Puts the pilot's ship right next to the incident's trader.</summary>
    private static void FlyUpTo(IncidentTestWorld w, PlayerSession s, NpcTrader trader)
        => Flight(w, s).PlayerPoses[s.State.PlayerId] = new SpacePlayerPose(new Vector3f(trader.Pos.X + 4f, trader.Pos.Y, trader.Pos.Z), 0f, false);

    /// <summary>What the pilot holds of an item, backpack and hold together (the hand-over and the reward use both).</summary>
    private static int Count(IncidentTestWorld w, PlayerSession s, string item)
        => new MaterialPool(IncidentTestWorld.Content, s.State, w.Server.Ship).Count(item);

    private static void Give(PlayerSession s, string item, int count) => Assert.Equal(0, s.State.Inventory.Add(item, count, 99));

    private static IncidentDefinition Def(string key) => IncidentTestWorld.Content.FindIncident(key)!;

    [Fact]
    public void LostCargo_AHeldTrader_AndThreeCrates_CarryingExactlyTheGoods()
    {
        var (w, s, id) = Started("inc_cargo_start", SvGameServer.LostCargoKey);
        using var _ = w;
        var inc = w.Server.OpenIncidentsForTest.Single();
        var trader = w.Server.IncidentTraderForTest(id);
        Assert.NotNull(trader);
        Assert.True(trader!.HeldByIncident);
        float fromPilot = (float)Math.Sqrt(trader.Pos.DistanceSquared(Flight(w, s).PlayerPoses[s.State.PlayerId].Pos));
        Assert.InRange(fromPilot, SvGameServer.IncidentTraderMinDistance - 0.01f, SvGameServer.IncidentTraderMaxDistance + 0.01f);

        var drops = Flight(w, s).Entities.Where(e => inc.SpaceEntityIds.Contains(e.Id)).ToList();
        Assert.Equal(3, drops.Count);
        Assert.All(drops, d => Assert.Equal(CombatEntityKind.ResourceDrop, d.Kind));
        Assert.All(drops, d => Assert.InRange((float)Math.Sqrt(d.Position.DistanceSquared(trader.Pos)), 19.99f, 40.01f));
        var carried = drops.SelectMany(d => d.Loot).Select(l => (l.Item, l.Count)).OrderBy(x => x.Item).ToList();
        var goods = Def(SvGameServer.LostCargoKey).Goods.Select(g => (g.Item, g.Count)).OrderBy(x => x.Item).ToList();
        Assert.Equal(goods, carried);

        var line = Assert.Single(w.Transport.Lines(s, SvGameServer.LostCargoStartLine));
        Assert.Equal(trader.Name, line.LineArg);
        Assert.Equal(SvGameServer.LostCargoChip, inc.ChipKey);
        Assert.Contains(w.Transport.To<SpaceWarpFx>(s), fx => fx.Arriving);
    }

    [Fact]
    public void TheHeldTrader_DoesNotMove_WhileTheServerTicks()
    {
        var (w, s, id) = Started("inc_cargo_hold", SvGameServer.LostCargoKey);
        using var _ = w;
        var trader = w.Server.IncidentTraderForTest(id)!;
        var at = trader.Pos;

        for (int i = 0; i < 20; i++)
        {
            w.Server.Tick(0.25);
        }

        Assert.Equal(at, trader.Pos);
        Assert.Contains(trader, Flight(w, s).Traders);
    }

    [Fact]
    public void LostCargo_AllGoodsAboard_HandedOverAtOnce_PaidOnce_TraderJumpsAway()
    {
        var (w, s, id) = Started("inc_cargo_handover", SvGameServer.LostCargoKey);
        using var _ = w;
        var def = Def(SvGameServer.LostCargoKey);
        var inc = w.Server.OpenIncidentsForTest.Single();
        var dropIds = inc.SpaceEntityIds.ToList();
        foreach (var g in def.Goods)
        {
            Give(s, g.Item, g.Count + 1); // one more of each than the trader lost
        }

        int knowledge = s.State.KnowledgePoints;
        var trader = w.Server.IncidentTraderForTest(id)!;
        FlyUpTo(w, s, trader);
        w.Server.TickIncidentsForTest();

        foreach (var g in def.Goods)
        {
            Assert.Equal(1, Count(w, s, g.Item) - RewardOf(def, g.Item));
        }

        foreach (var r in def.Reward)
        {
            Assert.True(Count(w, s, r.Item) >= r.Count, r.Item);
        }

        Assert.Equal(knowledge + def.Knowledge, s.State.KnowledgePoints);
        Assert.Equal(1, s.State.StepProgress["incident:lost_cargo"]);
        Assert.Empty(Assert.Single(w.Transport.Lines(s, SvGameServer.LostCargoThanksLine)).SpaceWaypointId); // it jumps away
        Assert.Empty(w.Server.OpenIncidentsForTest);
        Assert.DoesNotContain(trader, Flight(w, s).Traders);
        Assert.Contains(w.Transport.To<SpaceWarpFx>(s), fx => !fx.Arriving);
        Assert.DoesNotContain(Flight(w, s).Entities, e => dropIds.Contains(e.Id)); // the crates left floating went too

        w.Server.TickIncidentsForTest();
        Assert.Equal(knowledge + def.Knowledge, s.State.KnowledgePoints);
    }

    [Fact]
    public void LostCargo_CloseWithoutEverything_TakesNothing_AndSaysWhatIsMissingOnce()
    {
        var (w, s, id) = Started("inc_cargo_missing", SvGameServer.LostCargoKey);
        using var _ = w;
        var def = Def(SvGameServer.LostCargoKey);
        var allButLast = def.Goods.Take(def.Goods.Count - 1).ToList();
        foreach (var g in allButLast)
        {
            Give(s, g.Item, g.Count);
        }

        int knowledge = s.State.KnowledgePoints;
        FlyUpTo(w, s, w.Server.IncidentTraderForTest(id)!);
        w.Server.TickIncidentsForTest();
        w.Server.TickIncidentsForTest();

        foreach (var g in allButLast)
        {
            Assert.Equal(g.Count, Count(w, s, g.Item));
        }

        Assert.Equal(knowledge, s.State.KnowledgePoints);
        Assert.Single(w.Transport.Lines(s, SvGameServer.LostCargoMissingLine));
        Assert.Single(w.Server.OpenIncidentsForTest);
        Assert.NotNull(w.Server.IncidentTraderForTest(id));
    }

    [Fact]
    public void LostCargo_FarFromTheTrader_NothingHappens()
    {
        var (w, s, id) = Started("inc_cargo_far", SvGameServer.LostCargoKey);
        using var _ = w;
        foreach (var g in Def(SvGameServer.LostCargoKey).Goods)
        {
            Give(s, g.Item, g.Count);
        }

        w.Server.TickIncidentsForTest(); // the pilot is 90+ units away

        Assert.Single(w.Server.OpenIncidentsForTest);
        Assert.Empty(w.Transport.Lines(s, SvGameServer.LostCargoMissingLine));
        Assert.Empty(w.Transport.Lines(s, SvGameServer.LostCargoThanksLine));
        Assert.NotNull(w.Server.IncidentTraderForTest(id));
    }

    [Fact]
    public void LostCargo_EndingWithoutHandOver_RemovesTheTraderAndTheLeftoverCrates()
    {
        var (w, s, id) = Started("inc_cargo_end", SvGameServer.LostCargoKey);
        using var _ = w;
        var inc = w.Server.OpenIncidentsForTest.Single();
        var dropIds = inc.SpaceEntityIds.ToList();
        var trader = w.Server.IncidentTraderForTest(id)!;

        w.Server.EndIncidentForTest(id, completed: false);

        Assert.DoesNotContain(trader, Flight(w, s).Traders);
        Assert.False(trader.HeldByIncident);
        Assert.DoesNotContain(Flight(w, s).Entities, e => dropIds.Contains(e.Id));
        Assert.Contains(w.Transport.To<SpaceWarpFx>(s), fx => !fx.Arriving);
    }

    [Fact]
    public void LostCargo_LeftOverCrates_AreNeverKeptAsSalvage_WhenTheFlightCloses()
    {
        var (w, s, _) = Started("inc_cargo_teardown", SvGameServer.LostCargoKey);
        using var world = w;
        string instanceId = w.Server.SpaceInstanceIdForTest(s.State.PlayerId)!;

        w.Server.LeaveSpace(s.State.PlayerId);
        w.Server.TickIncidentsForTest();

        Assert.Empty(w.Server.OpenIncidentsForTest);
        Assert.Equal(0, w.Server.FloatingSalvageParkedForTest(instanceId));
    }

    [Fact]
    public void Breakdown_ExactlyOneEnergyCell_TakenOnce_Paid_TraderJumpsAway()
    {
        var (w, s, id) = Started("inc_breakdown_handover", SvGameServer.TraderBreakdownKey);
        using var _ = w;
        var def = Def(SvGameServer.TraderBreakdownKey);
        var need = Assert.Single(Assert.Single(def.Needs).Items);
        Assert.Equal(("energy_cell_1", 1), (need.Item, need.Count));
        Give(s, need.Item, 3);
        int knowledge = s.State.KnowledgePoints;
        var trader = w.Server.IncidentTraderForTest(id)!;
        Assert.Single(w.Transport.Lines(s, SvGameServer.TraderBreakdownStartLine), l => l.LineArg == trader.Name);

        FlyUpTo(w, s, trader);
        w.Server.TickIncidentsForTest();
        w.Server.TickIncidentsForTest();

        Assert.Equal(2 + RewardOf(def, need.Item), Count(w, s, need.Item));
        Assert.Equal(knowledge + def.Knowledge, s.State.KnowledgePoints);
        Assert.Single(w.Transport.Lines(s, SvGameServer.TraderBreakdownThanksLine));
        Assert.Empty(w.Server.OpenIncidentsForTest);
        Assert.DoesNotContain(trader, Flight(w, s).Traders);
        Assert.Contains(w.Transport.To<SpaceWarpFx>(s), fx => !fx.Arriving);
    }

    [Fact]
    public void Breakdown_NoCell_NothingTaken_MissingSaidOnce_TheTraderWaits()
    {
        var (w, s, id) = Started("inc_breakdown_missing", SvGameServer.TraderBreakdownKey);
        using var _ = w;
        Give(s, "iron_plate", 5);
        int knowledge = s.State.KnowledgePoints;

        FlyUpTo(w, s, w.Server.IncidentTraderForTest(id)!);
        w.Server.TickIncidentsForTest();
        w.Server.TickIncidentsForTest();

        Assert.Equal(5, Count(w, s, "iron_plate"));
        Assert.Equal(knowledge, s.State.KnowledgePoints);
        Assert.Single(w.Transport.Lines(s, SvGameServer.TraderBreakdownMissingLine));
        Assert.Single(w.Server.OpenIncidentsForTest);
        Assert.NotNull(w.Server.IncidentTraderForTest(id));
    }

    [Fact]
    public void Breakdown_EndingWithoutHelp_SendsTheTraderAway()
    {
        var (w, s, id) = Started("inc_breakdown_end", SvGameServer.TraderBreakdownKey);
        using var _ = w;
        var trader = w.Server.IncidentTraderForTest(id)!;

        w.Server.EndIncidentForTest(id, completed: false);

        Assert.False(trader.HeldByIncident);
        Assert.Null(w.Server.IncidentTraderForTest(id));
        var left = w.Server.TradersInSceneForTest(s.State.PlayerId).Where(t => t.Id == trader.Id).ToList();
        Assert.True(left.Count == 0 || left.All(t => t.Phase == "Departing" || t.Phase == "Done"));
    }

    [Fact]
    public void TwoPilots_OnlyTheOneWhoBringsItAll_IsPaid()
    {
        using var w = new IncidentTestWorld("inc_cargo_two");
        var a = w.OnFoot("Ada");
        var b = w.OnFoot("Bo");
        w.Fly(a);
        w.Fly(b);
        string id = w.Server.StartIncidentForTest(a, SvGameServer.TraderBreakdownKey)!;
        Assert.NotNull(id);
        Give(b, "energy_cell_1", 1);
        int ka = a.State.KnowledgePoints, kb = b.State.KnowledgePoints;
        var trader = w.Server.IncidentTraderForTest(id)!;

        FlyUpTo(w, a, trader);
        FlyUpTo(w, b, trader);
        w.Server.TickIncidentsForTest();

        Assert.Equal(ka, a.State.KnowledgePoints);
        Assert.Equal(kb + Def(SvGameServer.TraderBreakdownKey).Knowledge, b.State.KnowledgePoints);
        Assert.Empty(w.Server.OpenIncidentsForTest);
    }

    /// <summary>How many of <paramref name="item"/> the reward pays (so a count after the hand-over can be compared).</summary>
    private static int RewardOf(IncidentDefinition def, string item) => def.Reward.Where(r => r.Item == item).Sum(r => r.Count);
}
