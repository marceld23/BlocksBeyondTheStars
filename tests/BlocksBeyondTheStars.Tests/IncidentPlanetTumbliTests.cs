// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4159 / #4153 — the Tumblis' crash landing: the pod (a world object of existing blocks in many colours) on dry ground
/// 90–220 blocks away, two or three Tumblis in front of it, the marker and the row; the need is always one this world can
/// give; a partial hand-over takes nothing; the full one is taken once, pays the gift and the knowledge once (the
/// knowledge also to a helper nearby), and the pod lifts off with the Tumblis; everyone leaving takes pod and Tumblis away.
/// </summary>
public sealed class IncidentPlanetTumbliTests
{
    [Fact]
    public void TheStart_StandsThePatchworkPod_AndTwoOrThreeTumblis_AndMarksIt()
    {
        using var w = new IncidentTestWorld("inc_tumbli_start");
        var a = w.OnFoot("Ada");

        string id = w.Server.StartIncidentForTest(a, SvGameServer.TumbliCrashKey)!;

        Assert.NotNull(id);
        var inc = w.Server.OpenIncidentsForTest.Single();
        string owner = PodOwner(id);
        Assert.Contains(owner, w.Server.PlacedHullOwnersForTest());
        var pod = w.Transport.To<LandedShipState>(a).Last(m => m.PlayerId == owner && !m.Removed);
        Assert.Equal((SvGameServer.TumbliPodSize, SvGameServer.TumbliPodHeight, SvGameServer.TumbliPodSize), (pod.Width, pod.Height, pod.Length));
        Assert.True(pod.Tint.Where(t => t != 0).Distinct().Count() >= 3, "a patchwork of colours");
        Assert.Contains(BlockId("glass_clear"), pod.Block);
        Assert.Contains(BlockId("light_white"), pod.Block);
        Assert.InRange(FlatDistance(w, a.State.Position, inc.Site), 85.0, 225.0);

        Assert.InRange(inc.Npcs.Count, 2, 3);
        Assert.Equal(inc.Npcs.Count, inc.Npcs.Select(n => n.Name).Distinct().Count());
        foreach (var npc in inc.Npcs)
        {
            Assert.Equal(IncidentWire.TumbliLook, npc.Look);
            Assert.Equal(SvGameServer.TumbliRoleKey, npc.NameKey);
            Assert.Equal(SvGameServer.TumbliActivityKey, npc.ActivityKey);
            Assert.InRange(npc.Size, 0.66f, 0.72f);
            Assert.Contains(npc.SkinRgb, SvGameServer.TumbliSkins);
            Assert.NotEqual(npc.OutfitRgb, npc.LegsRgb);
            Assert.False(npc.IsRobot);
            Assert.True(NameGenerator.IsFullyClean(npc.Name));
            Assert.InRange(FlatDistance(w, npc.Pos, inc.Site), 0.0, 9.0);
        }

        Assert.Contains(w.Server.VisibleMarkersForTest("Ada"), m => m.Id == "incident:" + id);
        Assert.Equal(SvGameServer.TumbliChip, w.Server.ObjectiveKeyForTest("Ada"));
        Assert.Single(w.Transport.Lines(a, SvGameServer.TumbliStartLine));
    }

    [Fact]
    public void ThePod_IsTheSameForTheSameSeed_AndNeverEmpty()
    {
        var first = SvGameServer.TumbliPodCells(1234);
        var again = SvGameServer.TumbliPodCells(1234);

        Assert.Equal(first, again);
        Assert.NotEmpty(first);
        Assert.All(first, c => Assert.NotNull(IncidentTestWorld.Content.GetBlock(c.BlockKey)));
        Assert.All(first, c => Assert.InRange(c.Cell.X, 0, SvGameServer.TumbliPodSize - 1));
    }

    [Fact]
    public void TheNeed_IsNeverOneThisWorldCannotGive()
    {
        using var w = new IncidentTestWorld("inc_tumbli_need");
        var a = w.OnFoot("Ada");
        w.Server.SetWishFloraForTest(noPlants: true, toxicPlants: false);

        for (int run = 0; run < 6; run++)
        {
            string id = w.Server.StartIncidentForTest(a, SvGameServer.TumbliCrashKey)!;
            Assert.NotNull(id);
            var need = Need(w.Server.OpenIncidentsForTest.Single());
            Assert.True(string.IsNullOrEmpty(need.Requires), "no trees and no plants here, so no set that needs them");
            w.Server.EndIncidentForTest(id, completed: false);
        }
    }

    [Fact]
    public void APartialHandOver_TakesNothing()
    {
        using var w = new IncidentTestWorld("inc_tumbli_partial");
        var a = w.OnFoot("Ada");
        var inc = Start(w, a);
        var need = Need(inc).Items;
        Give(a, need.Take(need.Count - 1));
        Give(a, new[] { new ItemAmount(need[^1].Item, need[^1].Count - 1) });
        var before = Counts(a, need);

        TalkAndAnswer(w, a, inc.Npcs[0], 0);

        Assert.Equal(before, Counts(a, need));
        Assert.Equal(0, inc.Stage);
        Assert.Single(w.Server.OpenIncidentsForTest);
        Assert.False(a.State.StepProgress.ContainsKey("incident:" + SvGameServer.TumbliCrashKey));
        Assert.True(w.Transport.To<NpcDialogState>(a).Last().End); // the closing line says what is missing
    }

    [Fact]
    public void TheFullHandOver_IsTakenOnce_PaysOnce_HelpsTheNeighbour_AndThePodLeaves()
    {
        using var w = new IncidentTestWorld("inc_tumbli_full");
        var a = w.OnFoot("Ada");
        var b = w.OnFoot("Bo");
        var c = w.OnFoot("Cy");
        var inc = Start(w, a);
        string id = inc.Id;
        var need = Need(inc).Items;
        var start = Counts(a, need);
        Give(a, need);
        Give(a, new[] { new ItemAmount(need[0].Item, 1) }); // one more than asked: only the asked amount goes
        var tumbli = inc.Npcs[0];
        var names = inc.Npcs.Select(n => n.Name).ToList();
        b.State.Position = new Vector3f(tumbli.Pos.X + 4f, tumbli.Pos.Y, tumbli.Pos.Z);
        var gift = inc.Def.Gifts[int.Parse(inc.Vars["gift"], CultureInfo.InvariantCulture)];
        int giftBefore = a.State.Inventory.CountOf(gift[0].Item);
        int ka = a.State.KnowledgePoints, kb = b.State.KnowledgePoints, kc = c.State.KnowledgePoints;

        TalkAndAnswer(w, a, tumbli, 0);

        var expected = start.Select((n, i) => i == 0 ? n + 1 : n).ToList();
        Assert.Equal(expected, Counts(a, need));
        Assert.Equal(giftBefore + gift[0].Count, a.State.Inventory.CountOf(gift[0].Item));
        Assert.Equal(ka + inc.Def.Knowledge, a.State.KnowledgePoints);
        Assert.Equal(kb + inc.Def.Knowledge, b.State.KnowledgePoints);
        Assert.Equal(kc, c.State.KnowledgePoints);
        Assert.Contains(w.Transport.To<SoundFx>(a), fx => fx.SoundId == SvGameServer.TumbliChirpThanks);

        Give(a, need);
        TalkAndAnswer(w, a, tumbli, 0); // a second hand-over takes and pays nothing
        Assert.Equal(ka + inc.Def.Knowledge, a.State.KnowledgePoints);
        Assert.All(need, n => Assert.True(a.State.Inventory.CountOf(n.Item) >= n.Count));

        w.Server.AdvanceUptimeForTest(SvGameServer.TumbliLeaveDelay + 1);
        w.Server.TickIncidentsForTest();

        Assert.Empty(w.Server.OpenIncidentsForTest);
        Assert.DoesNotContain(PodOwner(id), w.Server.PlacedHullOwnersForTest());
        Assert.DoesNotContain(w.Server.NpcRosterForTest(), n => names.Contains(n.Name));
        var lift = w.Transport.To<ShipTransitFx>(a).Single(fx => fx.PlayerId == PodOwner(id));
        Assert.False(lift.Landing);
        int fxAt = w.Transport.To(a).IndexOf(lift);
        int goneAt = w.Transport.To(a).FindIndex(m => m is LandedShipState { Removed: true } s && s.PlayerId == PodOwner(id));
        Assert.True(fxAt >= 0 && goneAt > fxAt, "the lift-off FX comes before the removal, so the client flies the pod's own hull");
    }

    [Fact]
    public void EveryoneLeavingThePlanet_TakesPodAndTumblisAway()
    {
        using var w = new IncidentTestWorld("inc_tumbli_leave");
        var a = w.OnFoot("Ada");
        string body = a.CurrentLocationId;
        var inc = Start(w, a);
        var names = inc.Npcs.Select(n => n.Name).ToList();

        w.Fly(a);
        w.Server.TickIncidentsForTest();

        Assert.Empty(w.Server.OpenIncidentsForTest);
        Assert.True(w.Server.ActivateWorldForTest(body));
        Assert.DoesNotContain(PodOwner(inc.Id), w.Server.PlacedHullOwnersForTest());
        Assert.DoesNotContain(w.Server.NpcRosterForTest(), n => names.Contains(n.Name));
    }

    [Fact]
    public void VegaSaysSheKnowsNothingOfThem_OncePerPlayerWhoComesNear()
    {
        using var w = new IncidentTestWorld("inc_tumbli_seen");
        var a = w.OnFoot("Ada");
        var inc = Start(w, a);

        w.Server.TickIncidentsForTest();
        Assert.Empty(w.Transport.Lines(a, SvGameServer.TumbliSeenLine)); // still far away

        a.State.Position = new Vector3f(inc.Site.X + 12f, inc.Site.Y, inc.Site.Z);
        w.Server.TickIncidentsForTest();
        w.Server.TickIncidentsForTest();

        Assert.Single(w.Transport.Lines(a, SvGameServer.TumbliSeenLine));
    }

    [Fact]
    public void TalkingToATumbli_Chirps_AndOffersGiveOrLater()
    {
        using var w = new IncidentTestWorld("inc_tumbli_talk");
        var a = w.OnFoot("Ada");
        var inc = Start(w, a);
        var tumbli = inc.Npcs[0];
        a.State.Position = tumbli.Pos;

        w.Deliver(a, new TalkToNpcIntent { NpcId = tumbli.Id });

        Assert.Contains(w.Transport.To<SoundFx>(a), fx => fx.SoundId is SvGameServer.TumbliChirpTalkA or SvGameServer.TumbliChirpTalkB);
        var panel = w.Transport.To<NpcDialogState>(a).Last();
        Assert.Equal(2, panel.Choices.Length);
        Assert.False(panel.End);

        w.Deliver(a, new NpcDialogChoiceIntent { ChoiceIndex = 1, NpcId = tumbli.Id }); // later
        Assert.Equal(0, inc.Stage);
        Assert.Single(w.Server.OpenIncidentsForTest);
    }

    internal static Incident Start(IncidentTestWorld w, PlayerSession lead)
    {
        Assert.NotNull(w.Server.StartIncidentForTest(lead, SvGameServer.TumbliCrashKey));
        return w.Server.OpenIncidentsForTest.Single();
    }

    private static IncidentNeedSet Need(Incident inc) => inc.Def.Needs[int.Parse(inc.Vars["need"], CultureInfo.InvariantCulture)];

    private static string PodOwner(string id) => SvGameServer.IncidentObjectPrefix + id + ":" + SvGameServer.TumbliPodObject;

    private static ushort BlockId(string key) => IncidentTestWorld.Content.GetBlock(key)!.NumericId.Value;

    private static void Give(PlayerSession s, IEnumerable<ItemAmount> items)
    {
        foreach (var it in items)
        {
            if (it.Count > 0)
            {
                s.State.Inventory.Add(it.Item, it.Count, 999);
            }
        }
    }

    private static List<int> Counts(PlayerSession s, IEnumerable<ItemAmount> items) => items.Select(i => s.State.Inventory.CountOf(i.Item)).ToList();

    private static void TalkAndAnswer(IncidentTestWorld w, PlayerSession s, SvGameServer.ServerNpc npc, int answer)
    {
        s.State.Position = npc.Pos;
        w.Deliver(s, new TalkToNpcIntent { NpcId = npc.Id });
        w.Deliver(s, new NpcDialogChoiceIntent { ChoiceIndex = answer, NpcId = npc.Id });
    }

    /// <summary>The ground distance on the test world, the short way round its seams.</summary>
    internal static double FlatDistance(IncidentTestWorld w, Vector3f a, Vector3f b)
        => Math.Sqrt(WorldConstants.WrapDistanceSquared(new Vector3f(a.X, 0f, a.Z), new Vector3f(b.X, 0f, b.Z), w.Server.World.Circumference));
}
