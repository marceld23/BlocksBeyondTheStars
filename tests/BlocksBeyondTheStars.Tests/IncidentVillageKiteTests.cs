// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4164 — a kite in a tree: only near a village with a child at home and a tree in reach; the kite is an object just above
/// a real tree top; a player who gets close takes it down and carries it, the child cheers at the hand-over, the present,
/// the knowledge and the quartermaster's standing come once; at the end only the kite is gone.
/// </summary>
public sealed class IncidentVillageKiteTests
{
    private const string Village = "Kiteham";

    /// <summary>A village box round the player (its plaza where they stand) and, unless told otherwise, a child near it.</summary>
    private static (Vector3f Plaza, int Child) MakeVillage(IncidentTestWorld w, PlayerSession s, bool child = true)
    {
        var p = s.State.Position;
        int x = (int)Math.Floor(p.X), y = (int)Math.Floor(p.Y), z = (int)Math.Floor(p.Z);
        w.Server.RegisterTestSettlementForTest(Village, new Vector3i(x - 10, y - 1, z - 10), new Vector3i(x + 10, y + 8, z + 10));
        int id = -1;
        if (child)
        {
            id = w.Server.SpawnVillagerForTest(Village, new Vector3f(x + 3.5f, y, z + 0.5f));
            w.Server.MakeChildForTest(id);
        }

        return (new Vector3f(x + 0.5f, y, z + 0.5f), id);
    }

    /// <summary>A natural tree (no owner) about 25 blocks from the plaza: a five-log trunk and a crown; the top is returned.</summary>
    private static Vector3i Tree(IncidentTestWorld w, Vector3f plaza)
    {
        int x = (int)Math.Floor(plaza.X) + 25, z = (int)Math.Floor(plaza.Z);
        while ((((x % 16) + 16) % 16) < 3)
        {
            x++; // the kite's three columns in one chunk
        }

        int ground = w.Server.SurfaceHeightForTest(x, z);
        var log = IncidentTestWorld.Content.GetBlock("wood_log")!.NumericId;
        var leaves = IncidentTestWorld.Content.GetBlock("tree_leaves")!.NumericId;
        for (int y = ground + 1; y <= ground + 5; y++)
        {
            w.Server.World.SetBlock(new Vector3i(x, y, z), log);
        }

        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dz = -1; dz <= 1; dz++)
            {
                w.Server.World.SetBlock(new Vector3i(x + dx, ground + 6, z + dz), leaves);
            }
        }

        w.Server.World.SetBlock(new Vector3i(x, ground + 7, z), leaves);
        for (int dx = -3; dx <= 1; dx++)
        {
            for (int dy = ground + 8; dy <= ground + 14; dy++)
            {
                w.Server.World.SetBlock(new Vector3i(x + dx, dy, z), BlockId.Air);
            }
        }

        return new Vector3i(x, ground + 7, z);
    }

    private static bool IsTreeBlock(IncidentTestWorld w, Vector3i cell)
        => IncidentTestWorld.Content.BlockById(w.Server.World.GetBlock(cell)) is { } def && w.Server.TreeSpeciesForBlock(def.Key) is not null;

    private static string KiteOwner(string id) => "npc:incident:" + id + ":" + SvGameServer.KiteObjectName;

    [Fact]
    public void NoChildAtHome_IsNotFeasible()
    {
        using var w = new IncidentTestWorld("inc_kite_nochild");
        var s = w.OnFoot("Ada");
        var (plaza, _) = MakeVillage(w, s, child: false);
        Tree(w, plaza);

        Assert.Null(w.Server.StartIncidentForTest(s, "kite_tree"));
        Assert.Empty(w.Transport.Lines(s, SvGameServer.KiteStartLine));
    }

    [Fact]
    public void NoTree_IsNotFeasible()
    {
        using var w = new IncidentTestWorld("inc_kite_notree", c => c.StartPlanet = "crystal"); // airless: no tree grows there
        var s = w.OnFoot("Ada");
        var (plaza, _) = MakeVillage(w, s);
        Tree(w, plaza); // a stack of logs on a world without trees is no tree

        Assert.Null(w.Server.StartIncidentForTest(s, "kite_tree"));
        Assert.DoesNotContain(w.Server.PlacedHullOwnersForTest(), o => o.StartsWith("npc:incident:", StringComparison.Ordinal));
    }

    [Fact]
    public void TheKite_HangsJustAboveARealTreeTop_AndIsMarked()
    {
        using var w = new IncidentTestWorld("inc_kite_start");
        var s = w.OnFoot("Ada");
        var (plaza, _) = MakeVillage(w, s);
        Tree(w, plaza);

        string id = Assert.IsType<string>(w.Server.StartIncidentForTest(s, "kite_tree"));

        var top = Assert.IsType<Vector3i>(w.Server.KiteTreeTopForTest(id));
        var origin = Assert.IsType<Vector3i>(w.Server.KiteOriginForTest(id));
        Assert.True(IsTreeBlock(w, top), "the top is a log or a leaf of this world's trees");
        Assert.False(IsTreeBlock(w, new Vector3i(top.X, top.Y + 1, top.Z)), "nothing of the tree above its top");
        Assert.Equal((top.X - 2, top.Z), (origin.X, origin.Z));
        Assert.InRange(origin.Y, top.Y + 1, top.Y + 3);
        Assert.InRange(Math.Sqrt(((top.X + 0.5 - plaza.X) * (top.X + 0.5 - plaza.X)) + ((top.Z + 0.5 - plaza.Z) * (top.Z + 0.5 - plaza.Z))), 14.0, 71.0);
        Assert.Contains(KiteOwner(id), w.Server.PlacedHullOwnersForTest());
        Assert.Contains(w.Server.VisibleMarkersForTest(s.State.PlayerId), m => m.Id == "incident:" + id);
        Assert.Equal(SvGameServer.KiteChip, w.Server.ObjectiveKeyForTest(s.State.PlayerId));
        Assert.Equal(Village, Assert.Single(w.Transport.Lines(s, SvGameServer.KiteStartLine)).LineArg);
    }

    [Fact]
    public void TakenDown_AndBroughtToTheChild_TheChildCheers_AndTheRewardComesOnce()
    {
        using var w = new IncidentTestWorld("inc_kite_handover");
        var s = w.OnFoot("Ada");
        var (plaza, child) = MakeVillage(w, s);
        w.Server.AddSettlementMarkerForTest(Village, "mission_board", new Vector3f(plaza.X - 4f, plaza.Y + 0.5f, plaza.Z));
        Tree(w, plaza);
        string id = w.Server.StartIncidentForTest(s, "kite_tree")!;
        var origin = w.Server.KiteOriginForTest(id)!.Value;
        int knowledge = s.State.KnowledgePoints, berries = s.State.Inventory.CountOf("berries");

        w.Server.TickIncidentsForTest();
        Assert.Equal(string.Empty, w.Server.KiteCarrierForTest(id)); // too far below

        s.State.Position = new Vector3f(origin.X + 1.5f, origin.Y + 1f, origin.Z + 0.5f);
        w.Server.TickIncidentsForTest();
        Assert.Equal(s.State.PlayerId, w.Server.KiteCarrierForTest(id));
        Assert.DoesNotContain(KiteOwner(id), w.Server.PlacedHullOwnersForTest());
        Assert.Single(w.Transport.Lines(s, SvGameServer.KiteGotLine));
        Assert.Equal(SvGameServer.KiteChildChip, w.Server.ObjectiveKeyForTest(s.State.PlayerId));

        var at = w.Server.NpcRoutineForTest(child).Pos;
        s.State.Position = new Vector3f(at.X + 2f, at.Y, at.Z);
        w.Server.TickIncidentsForTest();

        Assert.Empty(w.Server.OpenIncidentsForTest);
        Assert.Contains(w.Transport.To<NpcGreeting>(s), g => g.NpcId == child && g.Gesture == NpcGestures.Cheer);
        Assert.Equal(knowledge + 1, s.State.KnowledgePoints);
        Assert.Equal(berries + 4, s.State.Inventory.CountOf("berries"));
        Assert.Contains(s.State.NpcMemory, kv => kv.Key.EndsWith(":quartermaster", StringComparison.Ordinal)
                                                 && kv.Value.Log.Any(l => l.Kind == NpcInteractionKind.MissionAccepted));
        Assert.Single(w.Transport.Lines(s, SvGameServer.KiteDoneLine));

        w.Server.TickIncidentsForTest();
        Assert.Equal(knowledge + 1, s.State.KnowledgePoints); // once
    }

    [Fact]
    public void AnIllChild_LosesNoKite_ButOneThatFellIllMeanwhileTakesItInBed()
    {
        using var w = new IncidentTestWorld("inc_kite_sick");
        var s = w.OnFoot("Ada");
        var (plaza, child) = MakeVillage(w, s);
        Tree(w, plaza);
        var bed = new Vector3i((int)Math.Floor(plaza.X) + 5, (int)Math.Floor(plaza.Y), (int)Math.Floor(plaza.Z));
        int head = ShapeCode.Pack((int)BlockShape.BedHead, 0);
        var bedId = IncidentTestWorld.Content.GetBlock("bed")!.NumericId;
        w.Server.World.SetBlock(bed, bedId, 0, 0, head);
        w.Server.World.SetBlock(new Vector3i(bed.X, bed.Y, bed.Z + 1), bedId, 0, 0, FurnitureShapes.BedPartnerDescriptor(head));
        w.Server.GiveBedForTest(child, bed);

        w.Server.SetSickShareForTest(1, chairShare: 0);
        Assert.Null(w.Server.StartIncidentForTest(s, "kite_tree"));

        w.Server.SetSickShareForTest(0);
        string id = Assert.IsType<string>(w.Server.StartIncidentForTest(s, "kite_tree"));
        var origin = w.Server.KiteOriginForTest(id)!.Value;
        var village = s.State.Position;
        s.State.Position = new Vector3f(origin.X + 1.5f, origin.Y + 1f, origin.Z + 0.5f);
        w.Server.TickIncidentsForTest();
        Assert.Equal(s.State.PlayerId, w.Server.KiteCarrierForTest(id));

        w.Server.SetSickShareForTest(1, chairShare: 0);
        for (int i = 0; i < 240 && w.Server.NpcRoutineForTest(child).Pose != 2; i++)
        {
            s.State.Position = new Vector3f(village.X - 12f, village.Y, village.Z); // in the village, too far away to hand it over
            w.Server.SetLocalDayFractionForTest(0.45, plaza.X);
            s.State.Health = s.State.Oxygen = s.State.Hunger = 100f;
            w.Server.TickForTest(0.25);
        }

        Assert.Equal((2, "npc.activity.sick"), ((int)w.Server.NpcRoutineForTest(child).Pose, w.Server.NpcRoutineForTest(child).Activity));
        Assert.Single(w.Server.OpenIncidentsForTest);
        var at = w.Server.NpcRoutineForTest(child).Pos;
        s.State.Position = new Vector3f(at.X + 2f, at.Y, at.Z);
        w.Server.TickIncidentsForTest();
        Assert.Empty(w.Server.OpenIncidentsForTest);
        Assert.Contains(w.Transport.To<NpcGreeting>(s), g => g.NpcId == child && g.Gesture == NpcGestures.Cheer);
    }

    [Fact]
    public void TheEnd_TakesOnlyTheKiteAway()
    {
        using var w = new IncidentTestWorld("inc_kite_end");
        var s = w.OnFoot("Ada");
        var (plaza, child) = MakeVillage(w, s);
        Tree(w, plaza);
        string id = w.Server.StartIncidentForTest(s, "kite_tree")!;
        var top = w.Server.KiteTreeTopForTest(id)!.Value;
        var topBlock = w.Server.World.GetBlock(top);

        w.Server.EndIncidentForTest(id, completed: false);

        Assert.DoesNotContain(KiteOwner(id), w.Server.PlacedHullOwnersForTest());
        Assert.Contains(w.Server.NpcRosterForTest(), n => n.Id == child); // the village's own child stays
        Assert.Equal(topBlock, w.Server.World.GetBlock(top)); // the tree is untouched
        Assert.DoesNotContain(w.Server.VisibleMarkersForTest(s.State.PlayerId), m => m.Id == "incident:" + id);
    }
}
