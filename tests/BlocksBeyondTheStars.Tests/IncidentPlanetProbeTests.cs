// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Geometry;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4160 — the old survey probe: a small world object with a dark lamp 120–260 blocks away, marked; walking up to it brings
/// VEGA's Repair button; the repair takes exactly the parts, once, turns the lamp blue and reads the player's next record
/// (the six in order before one repeats); missing parts take nothing; about 90 seconds later the probe is gone.
/// </summary>
public sealed class IncidentPlanetProbeTests
{
    [Fact]
    public void TheStart_LaysADarkProbe_AndMarksIt()
    {
        using var w = new IncidentTestWorld("inc_probe_start");
        var a = w.OnFoot("Ada");

        var inc = Start(w, a);

        var probe = LastProbeState(w, a, inc);
        Assert.InRange(probe.Block.Length, 5, 8);
        Assert.Contains(BlockId(SvGameServer.ProbeLampDark), probe.Block);
        Assert.DoesNotContain(BlockId(SvGameServer.ProbeLampLit), probe.Block);
        Assert.InRange(IncidentPlanetTumbliTests.FlatDistance(w, a.State.Position, inc.Site), 115.0, 265.0);
        Assert.Contains(w.Server.VisibleMarkersForTest("Ada"), m => m.Id == "incident:" + inc.Id);
        Assert.Equal(SvGameServer.ProbeChip, w.Server.ObjectiveKeyForTest("Ada"));
        Assert.Single(w.Transport.Lines(a, SvGameServer.ProbeStartLine));
    }

    [Fact]
    public void WalkingUpToIt_BringsTheRepairButton_Once()
    {
        using var w = new IncidentTestWorld("inc_probe_found");
        var a = w.OnFoot("Ada");
        var inc = Start(w, a);

        GoTo(a, inc, 3f);
        w.Server.TickIncidentsForTest();
        w.Server.TickIncidentsForTest();

        var line = Assert.Single(w.Transport.Lines(a, SvGameServer.ProbeFoundLine));
        Assert.True(ShipAiChoices.TryDecode(Assert.Single(line.Choices), out string label, out string action, out string pack, out string choice));
        Assert.Equal((SvGameServer.ProbeRepairLabel, IncidentWire.ChoiceAction, inc.Id, "repair"), (label, action, pack, choice));
        Assert.False(string.IsNullOrEmpty(line.LineArg)); // it names the parts
    }

    [Fact]
    public void TheRepair_TakesExactlyTheParts_Once_AndLightsTheLampBlue()
    {
        using var w = new IncidentTestWorld("inc_probe_repair");
        var a = w.OnFoot("Ada");
        var inc = Start(w, a);
        int cables = a.State.Inventory.CountOf("cable"), cells = a.State.Inventory.CountOf("energy_cell_1");
        a.State.Inventory.Add("cable", 3, 999);
        a.State.Inventory.Add("energy_cell_1", 2, 999);
        int knowledge = a.State.KnowledgePoints;
        GoTo(a, inc, 3f);

        Repair(w, a, inc);
        Repair(w, a, inc);

        Assert.Equal(cables + 1, a.State.Inventory.CountOf("cable"));
        Assert.Equal(cells + 1, a.State.Inventory.CountOf("energy_cell_1"));
        Assert.Equal(knowledge + inc.Def.Knowledge, a.State.KnowledgePoints);
        var keys = w.Transport.LineKeys(a);
        int repaired = keys.IndexOf(SvGameServer.ProbeRepairedLine);
        Assert.True(repaired >= 0);
        Assert.Equal(SvGameServer.ProbeRecordKey(0), keys[repaired + 1]);
        Assert.Single(keys, SvGameServer.ProbeRepairedLine);
        var probe = LastProbeState(w, a, inc);
        Assert.Contains(BlockId(SvGameServer.ProbeLampLit), probe.Block);
        Assert.DoesNotContain(BlockId(SvGameServer.ProbeLampDark), probe.Block);
    }

    [Fact]
    public void MissingParts_TakeNothing()
    {
        using var w = new IncidentTestWorld("inc_probe_missing");
        var a = w.OnFoot("Ada");
        var inc = Start(w, a);
        a.State.Inventory.Add("cable", 1, 999);
        int cables = a.State.Inventory.CountOf("cable");
        int knowledge = a.State.KnowledgePoints;
        GoTo(a, inc, 3f);

        Repair(w, a, inc);

        Assert.Single(w.Transport.Lines(a, SvGameServer.ProbeMissingLine));
        Assert.Equal(cables, a.State.Inventory.CountOf("cable"));
        Assert.Equal(knowledge, a.State.KnowledgePoints);
        Assert.Equal(0, inc.Stage);
    }

    [Fact]
    public void FromFarAway_TheRepairWaits()
    {
        using var w = new IncidentTestWorld("inc_probe_far");
        var a = w.OnFoot("Ada");
        var inc = Start(w, a);
        a.State.Inventory.Add("cable", 2, 999);
        a.State.Inventory.Add("energy_cell_1", 1, 999);
        int cables = a.State.Inventory.CountOf("cable");
        GoTo(a, inc, 20f);

        Repair(w, a, inc);

        Assert.Single(w.Transport.Lines(a, SvGameServer.ProbeTooFarLine));
        Assert.Equal(cables, a.State.Inventory.CountOf("cable"));
    }

    [Fact]
    public void EachPlayerHearsTheSixRecordsInOrder_BeforeOneRepeats()
    {
        Assert.Equal(
            new[] { 1, 2, 3, 4, 5, 6, 1, 2 }.Select(n => SvGameServer.ProbeRecordPrefix + n),
            Enumerable.Range(0, 8).Select(SvGameServer.ProbeRecordKey));

        using var w = new IncidentTestWorld("inc_probe_records");
        var a = w.OnFoot("Ada");
        Assert.Equal(SvGameServer.ProbeRecordKey(0), RepairOnce(w, a));
        Assert.Equal(SvGameServer.ProbeRecordKey(1), RepairOnce(w, a));
        a.State.StepProgress["incident:" + SvGameServer.SpsProbeKey] = 5;
        Assert.Equal(SvGameServer.ProbeRecordPrefix + "6", RepairOnce(w, a));
        Assert.Equal(SvGameServer.ProbeRecordPrefix + "1", RepairOnce(w, a));
    }

    [Fact]
    public void TheLitProbe_IsGoneAfterItsTime()
    {
        using var w = new IncidentTestWorld("inc_probe_gone");
        var a = w.OnFoot("Ada");
        var inc = Start(w, a);
        string owner = Owner(inc);
        a.State.Inventory.Add("cable", 2, 999);
        a.State.Inventory.Add("energy_cell_1", 1, 999);
        GoTo(a, inc, 3f);
        Repair(w, a, inc);

        w.Server.AdvanceUptimeForTest(SvGameServer.ProbeLitSeconds - 5);
        w.Server.TickIncidentsForTest();
        Assert.Single(w.Server.OpenIncidentsForTest);
        Assert.Contains(owner, w.Server.PlacedHullOwnersForTest());

        w.Server.AdvanceUptimeForTest(10);
        w.Server.TickIncidentsForTest();
        Assert.Empty(w.Server.OpenIncidentsForTest);
        Assert.DoesNotContain(owner, w.Server.PlacedHullOwnersForTest());
    }

    private static Incident Start(IncidentTestWorld w, PlayerSession lead)
    {
        Assert.NotNull(w.Server.StartIncidentForTest(lead, SvGameServer.SpsProbeKey));
        return w.Server.OpenIncidentsForTest.Single();
    }

    /// <summary>One whole run for the player: start, walk up, repair with the parts, the record key heard, the probe gone.</summary>
    private static string RepairOnce(IncidentTestWorld w, PlayerSession a)
    {
        var home = a.State.Position;
        var inc = Start(w, a);
        a.State.Inventory.Add("cable", 2, 999);
        a.State.Inventory.Add("energy_cell_1", 1, 999);
        GoTo(a, inc, 3f);
        int before = w.Transport.LineKeys(a).Count;
        Repair(w, a, inc);
        string record = w.Transport.LineKeys(a).Skip(before).Single(k => k.StartsWith(SvGameServer.ProbeRecordPrefix, System.StringComparison.Ordinal));
        w.Server.AdvanceUptimeForTest(SvGameServer.ProbeLitSeconds + 1);
        w.Server.TickIncidentsForTest();
        Assert.Empty(w.Server.OpenIncidentsForTest);
        a.State.Position = home;
        return record;
    }

    private static void GoTo(PlayerSession a, Incident inc, float away)
        => a.State.Position = new Vector3f(inc.Site.X + away, inc.Site.Y, inc.Site.Z);

    private static void Repair(IncidentTestWorld w, PlayerSession a, Incident inc)
        => w.Deliver(a, new StoryPackIntent { Action = IncidentWire.ChoiceAction, PackId = inc.Id, ChapterId = "repair" });

    private static string Owner(Incident inc) => SvGameServer.IncidentObjectPrefix + inc.Id + ":" + SvGameServer.ProbeObject;

    private static LandedShipState LastProbeState(IncidentTestWorld w, PlayerSession a, Incident inc)
        => w.Transport.To<LandedShipState>(a).Last(m => m.PlayerId == Owner(inc) && !m.Removed);

    private static ushort BlockId(string key) => IncidentTestWorld.Content.GetBlock(key)!.NumericId.Value;
}
