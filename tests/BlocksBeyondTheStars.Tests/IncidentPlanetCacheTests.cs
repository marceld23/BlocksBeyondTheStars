// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Geometry;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4161 / #4162 — the two treasure hunts. The bottle lies on dry ground right beside open water; walking up to it reveals an
/// ordinary treasure chest 80–220 blocks on, on dry ground, marked; looting it pays everyone near once and completes. The
/// unknown signal: "Later" ends it with nothing left; "Tune in" opens the Signal Tuner; decoded, a cache chest appears and is
/// marked (knowledge only for a played run, none for VEGA's own decoding); looting it completes.
/// </summary>
public sealed class IncidentPlanetCacheTests
{
    private const string WaterWorld = "ocean";

    [Fact]
    public void TheBottle_LiesOnDryGround_RightBesideTheWater()
    {
        using var w = new IncidentTestWorld("inc_bottle_shore", c => c.StartPlanet = WaterWorld);
        var a = w.OnFoot("Ada");

        var inc = StartBottle(w, a);

        var cell = inc.Site.ToBlock();
        ushort water = BlockId("water");
        Assert.NotEqual(water, w.Server.World.GetBlock(cell).Value);
        Assert.NotEqual(water, w.Server.World.GetBlock(new Vector3i(cell.X, cell.Y - 1, cell.Z)).Value);
        Assert.False(w.Server.World.GetBlock(new Vector3i(cell.X, cell.Y - 1, cell.Z)).IsAir); // standing on ground
        bool besideWater = new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }.Any(d =>
            Enumerable.Range(cell.Y - 4, 6).Any(y => w.Server.World.GetBlock(new Vector3i(cell.X + d.Item1, y, cell.Z + d.Item2)).Value == water));
        Assert.True(besideWater);
        Assert.InRange(IncidentPlanetTumbliTests.FlatDistance(w, a.State.Position, inc.Site), 29.0, 161.0);
        Assert.Contains(Owner(inc, SvGameServer.BottleObject), w.Server.PlacedHullOwnersForTest());
        Assert.Equal(SvGameServer.BottleChip, w.Server.ObjectiveKeyForTest("Ada"));
        Assert.Single(w.Transport.Lines(a, SvGameServer.BottleStartLine));
    }

    [Fact]
    public void FindingTheBottle_RevealsAReachableChest_AndLootingItPaysOnce()
    {
        using var w = new IncidentTestWorld("inc_bottle_chest", c => c.StartPlanet = WaterWorld);
        var a = w.OnFoot("Ada");
        var b = w.OnFoot("Bo");
        var inc = StartBottle(w, a);
        var bottle = inc.Site;
        a.State.Position = new Vector3f(bottle.X + 1f, bottle.Y, bottle.Z);

        w.Server.TickIncidentsForTest();

        Assert.Single(w.Transport.Lines(a, SvGameServer.BottleFoundLine));
        Assert.DoesNotContain(Owner(inc, SvGameServer.BottleObject), w.Server.PlacedHullOwnersForTest());
        var chest = AssertChestAt(w, a, inc);
        Assert.InRange(IncidentPlanetTumbliTests.FlatDistance(w, bottle, inc.Site), 75.0, 225.0);
        Assert.Equal(SvGameServer.BottleChestChip, w.Server.ObjectiveKeyForTest("Ada"));

        int ka = a.State.KnowledgePoints, kb = b.State.KnowledgePoints;
        var at = new Vector3f(chest.Position.X + 0.5f, chest.Position.Y, chest.Position.Z + 0.5f);
        a.State.Position = at;
        b.State.Position = new Vector3f(at.X + 5f, at.Y, at.Z);
        w.Server.LootContainer(a.State.PlayerId, chest.Id);
        w.Server.TickIncidentsForTest();
        w.Server.TickIncidentsForTest();

        Assert.Empty(w.Server.OpenIncidentsForTest);
        Assert.Equal(ka + inc.Def.Knowledge, a.State.KnowledgePoints);
        Assert.Equal(kb + inc.Def.Knowledge, b.State.KnowledgePoints);
        Assert.Single(w.Transport.Lines(a, SvGameServer.BottleDoneLine));
    }

    [Fact]
    public void Later_EndsTheSignal_WithNothingLeftBehind()
    {
        using var w = new IncidentTestWorld("inc_signal_later");
        var a = w.OnFoot("Ada");
        int containers = w.Server.Containers.Count;
        var inc = StartSignal(w, a);

        Choose(w, a, inc, "later");

        Assert.Empty(w.Server.OpenIncidentsForTest);
        Assert.Single(w.Transport.Lines(a, SvGameServer.SignalLaterLine));
        Assert.Equal(containers, w.Server.Containers.Count);
        Assert.DoesNotContain(w.Server.VisibleMarkersForTest("Ada"), m => m.Id == "incident:" + inc.Id);
        Assert.NotEqual(SvGameServer.SignalChip, w.Server.ObjectiveKeyForTest("Ada"));
    }

    [Fact]
    public void TuneIn_OpensTheSignalTuner()
    {
        using var w = new IncidentTestWorld("inc_signal_tune");
        var a = w.OnFoot("Ada");
        var inc = StartSignal(w, a);
        var start = Assert.Single(w.Transport.Lines(a, SvGameServer.SignalStartLine));
        Assert.Equal(2, start.Choices.Length);

        Choose(w, a, inc, "tune");

        var game = w.Transport.To<StoryMinigameStart>(a).Last();
        Assert.Equal((SvGameServer.SignalTunerGame, IncidentWire.MinigameContextPrefix + inc.Id), (game.Game, game.Context));
    }

    [Fact]
    public void ADecodedSignal_MarksACache_PaysTheDecoder_AndLootingCompletes()
    {
        using var w = new IncidentTestWorld("inc_signal_done");
        var a = w.OnFoot("Ada");
        var inc = StartSignal(w, a);
        int knowledge = a.State.KnowledgePoints;
        Choose(w, a, inc, "tune");

        Result(w, a, inc, completed: true);

        Assert.Single(w.Transport.Lines(a, SvGameServer.SignalDecodedLine));
        Assert.Equal(knowledge + inc.Def.Knowledge, a.State.KnowledgePoints);
        var chest = AssertChestAt(w, a, inc);
        Assert.InRange(IncidentPlanetTumbliTests.FlatDistance(w, a.State.Position, inc.Site), 55.0, 185.0);
        Assert.Equal(SvGameServer.SignalCacheChip, w.Server.ObjectiveKeyForTest("Ada"));

        a.State.Position = new Vector3f(chest.Position.X + 0.5f, chest.Position.Y, chest.Position.Z + 0.5f);
        w.Server.LootContainer(a.State.PlayerId, chest.Id);
        w.Server.TickIncidentsForTest();

        Assert.Empty(w.Server.OpenIncidentsForTest);
        Assert.Single(w.Transport.Lines(a, SvGameServer.SignalDoneLine));
        Assert.Equal(knowledge + inc.Def.Knowledge, a.State.KnowledgePoints); // the loot pays no second time
    }

    [Fact]
    public void ASkippedSignal_StillMarksTheCache_ButPaysNoKnowledge()
    {
        using var w = new IncidentTestWorld("inc_signal_skip");
        var a = w.OnFoot("Ada");
        var inc = StartSignal(w, a);
        int knowledge = a.State.KnowledgePoints;
        Choose(w, a, inc, "tune");

        Result(w, a, inc, completed: false);
        Result(w, a, inc, completed: false);
        Result(w, a, inc, skip: true);

        Assert.Single(w.Transport.Lines(a, SvGameServer.SignalDecodedSelfLine));
        Assert.Equal(knowledge, a.State.KnowledgePoints);
        AssertChestAt(w, a, inc);
    }

    private static Incident StartBottle(IncidentTestWorld w, PlayerSession lead)
    {
        Assert.NotNull(w.Server.StartIncidentForTest(lead, SvGameServer.BottlePostKey));
        return w.Server.OpenIncidentsForTest.Single();
    }

    private static Incident StartSignal(IncidentTestWorld w, PlayerSession lead)
    {
        Assert.NotNull(w.Server.StartIncidentForTest(lead, SvGameServer.UnknownSignalKey));
        return w.Server.OpenIncidentsForTest.Single();
    }

    /// <summary>The incident's chest: an ordinary treasure chest container, on the planet map as a treasure, the marker on it,
    /// standing in a free cell on solid dry ground.</summary>
    private static StoredContainer AssertChestAt(IncidentTestWorld w, PlayerSession a, Incident inc)
    {
        var chest = w.Server.Containers.Single(c => c.Id == inc.Vars["cache"]);
        Assert.StartsWith("loot_chest_", chest.Id, System.StringComparison.Ordinal);
        Assert.NotEmpty(chest.Items);
        Assert.Contains(w.Server.PlanetPoisForTest("Ada"), p => p.Type == "treasure"
            && System.Math.Abs(p.X - (chest.Position.X + 0.5f)) < 0.01f && System.Math.Abs(p.Z - (chest.Position.Z + 0.5f)) < 0.01f);
        Assert.Contains(w.Server.VisibleMarkersForTest("Ada"), m => m.Id == "incident:" + inc.Id);
        Assert.Equal(chest.Position, inc.Site.ToBlock());
        var below = w.Server.World.GetBlock(new Vector3i(chest.Position.X, chest.Position.Y - 1, chest.Position.Z));
        Assert.False(below.IsAir);
        Assert.NotEqual(BlockId("water"), below.Value);
        Assert.NotEqual(BlockId("lava"), below.Value);
        Assert.NotEqual(BlockId("water"), w.Server.World.GetBlock(chest.Position).Value);
        return chest;
    }

    private static void Choose(IncidentTestWorld w, PlayerSession a, Incident inc, string choice)
        => w.Deliver(a, new StoryPackIntent { Action = IncidentWire.ChoiceAction, PackId = inc.Id, ChapterId = choice });

    private static void Result(IncidentTestWorld w, PlayerSession a, Incident inc, bool completed = false, bool skip = false)
        => w.Server.StoryMinigameResultForTest(a, new StoryMinigameResultIntent
        {
            Game = SvGameServer.SignalTunerGame,
            Context = IncidentWire.MinigameContextPrefix + inc.Id,
            Completed = completed,
            Skip = skip,
        });

    private static string Owner(Incident inc, string name) => SvGameServer.IncidentObjectPrefix + inc.Id + ":" + name;

    private static ushort BlockId(string key) => IncidentTestWorld.Content.GetBlock(key)!.NumericId.Value;
}
