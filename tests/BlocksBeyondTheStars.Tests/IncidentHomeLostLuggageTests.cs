// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4168 — a traveller's lost suitcase aboard a station: only aboard a station no player built and no derelict; the
/// traveller stands by the trade post, the suitcase (a crate with an empty container) on a free standable floor cell by
/// another room, marked, with its objective row; walking up to it picks it up, the carrier's hand-over pays once; in every
/// ending the cell is what it was and the container is gone.
/// </summary>
public sealed class IncidentHomeLostLuggageTests
{
    [Fact]
    public void TheSuitcase_StandsOnAFreeFloorCell_AwayFromTheTradePost_MarkedAndInTheRow()
    {
        using var w = new IncidentTestWorld("inc_luggage_start");
        var a = w.OnFoot("Ada");
        Board(w, a);

        string id = w.Server.StartIncidentForTest(a, "lost_luggage")!;

        Assert.NotNull(id);
        var scene = w.Server.LuggageSceneForTest(id)!.Value;
        var cell = scene.Cell;
        Assert.True(scene.Standing);
        Assert.Equal("crate", Block(w, cell));
        Assert.Equal("air", Block(w, new Vector3i(cell.X, cell.Y + 1, cell.Z)));  // room to walk up to it
        Assert.NotEqual("air", Block(w, new Vector3i(cell.X, cell.Y - 1, cell.Z))); // on a real floor
        var crate = Assert.Single(w.Server.Containers, c => c.Id == scene.ContainerId);
        Assert.Equal(("crate", cell), (crate.Kind, crate.Position));
        Assert.Empty(crate.Items);

        var vendor = w.Server.SpaceStationMarkers.First(m => m.Type == "vendor").Pos;
        var floor = new Vector3f(cell.X + 0.5f, cell.Y + 0.5f, cell.Z + 0.5f);
        Assert.True(floor.DistanceSquared(vendor) >= 5.5f * 5.5f, "the suitcase stands by another room");
        var traveller = Assert.Single(w.Server.OpenIncidentsForTest.Single().Npcs);
        Assert.Equal(SvGameServer.LuggageTravellerRoleKey, traveller.NameKey);
        Assert.InRange(System.Math.Sqrt(new Vector3f(traveller.Pos.X, vendor.Y, traveller.Pos.Z).DistanceSquared(vendor)), 1.9, 4.5);

        Assert.Contains(w.Server.VisibleMarkersForTest("Ada"), m => m.Id == "incident:" + id);
        Assert.Equal(SvGameServer.LuggageChip, w.Server.ObjectiveKeyForTest("Ada"));
        Assert.Single(w.Transport.Lines(a, SvGameServer.LuggageStartLine));
    }

    [Fact]
    public void PickUp_AndHandOver_PayTheCarrierOnce_AndTheTravellerLeaves()
    {
        using var w = new IncidentTestWorld("inc_luggage_handover");
        var a = w.OnFoot("Ada");
        var b = w.OnFoot("Bo");
        Board(w, a);
        Board(w, b);
        int knowledge = a.State.KnowledgePoints;
        int medpacks = a.State.Inventory.CountOf("medpack");
        string id = w.Server.StartIncidentForTest(a, "lost_luggage")!;
        var traveller = w.Server.OpenIncidentsForTest.Single().Npcs.Single();
        var cell = w.Server.LuggageSceneForTest(id)!.Value.Cell;

        // Asked first: where it might be, and one answer.
        StandBy(a, traveller.Pos);
        w.Server.TalkToNpcForTest("Ada", traveller.Id);
        Assert.Single(w.Transport.To<NpcDialogState>(a).Last().Choices);
        w.Server.ChooseDialogForTest("Ada", 0);
        Assert.True(w.Transport.To<NpcDialogState>(a).Last().End);

        // Walking up to it picks it up: the crate and its container go, the marker and the row move to the traveller.
        a.State.Position = new Vector3f(cell.X + 0.5f, cell.Y, cell.Z + 2.4f);
        w.Server.TickIncidentsForTest();
        var carried = w.Server.LuggageSceneForTest(id)!.Value;
        Assert.Equal((false, "Ada"), (carried.Standing, carried.Carrier));
        Assert.Equal("air", Block(w, cell));
        Assert.DoesNotContain(w.Server.Containers, c => c.Id == carried.ContainerId);
        Assert.Single(w.Transport.Lines(a, SvGameServer.LuggageGotLine));
        Assert.Equal(SvGameServer.LuggageOwnerChip, w.Server.ObjectiveKeyForTest("Ada"));
        Assert.Contains(w.Server.VisibleMarkersForTest("Bo"), m => m.Id == "incident:" + id);

        // Someone else is asked to wait; the carrier hands it over and is paid once.
        StandBy(b, traveller.Pos);
        w.Server.TalkToNpcForTest("Bo", traveller.Id);
        Assert.Equal(1, w.Server.OpenIncidentsForTest.Single().Stage);
        StandBy(a, traveller.Pos);
        w.Server.TalkToNpcForTest("Ada", traveller.Id);
        w.Server.TalkToNpcForTest("Ada", traveller.Id);

        Assert.Equal(knowledge + 1, a.State.KnowledgePoints);
        Assert.Equal(medpacks + 1, a.State.Inventory.CountOf("medpack"));
        Assert.Equal(1, a.State.StepProgress["incident:lost_luggage"]);
        Assert.False(b.State.StepProgress.ContainsKey("incident:lost_luggage"));
        Assert.DoesNotContain(w.Server.VisibleMarkersForTest("Ada"), m => m.Id == "incident:" + id);

        // A few seconds later it is done and the traveller is gone.
        w.Server.TickIncidentsForTest();
        Assert.Single(w.Server.OpenIncidentsForTest);
        w.Server.AdvanceUptimeForTest(SvGameServer.LuggageLeaveDelay + 0.5);
        w.Server.TickIncidentsForTest();
        Assert.Empty(w.Server.OpenIncidentsForTest);
        Assert.DoesNotContain(w.Server.NpcRosterForTest(), n => n.Id == traveller.Id && n.Name == traveller.Name);
        Assert.Equal(knowledge + 1, a.State.KnowledgePoints);
    }

    [Fact]
    public void RunningOut_RestoresTheCell_AndRemovesContainerAndTraveller()
    {
        using var w = new IncidentTestWorld("inc_luggage_expire");
        var a = w.OnFoot("Ada");
        Board(w, a);
        string id = w.Server.StartIncidentForTest(a, "lost_luggage")!;
        var scene = w.Server.LuggageSceneForTest(id)!.Value;
        var traveller = w.Server.OpenIncidentsForTest.Single().Npcs.Single();

        w.Server.AdvanceUptimeForTest(601);
        w.Server.TickIncidentsForTest();

        Assert.Empty(w.Server.OpenIncidentsForTest);
        Assert.Equal("air", Block(w, scene.Cell));
        Assert.DoesNotContain(w.Server.Containers, c => c.Id == scene.ContainerId);
        Assert.DoesNotContain(w.Server.NpcRosterForTest(), n => n.Id == traveller.Id && n.Name == traveller.Name);
        Assert.NotEqual(SvGameServer.LuggageChip, w.Server.ObjectiveKeyForTest("Ada"));
    }

    [Fact]
    public void EveryoneLeaving_RestoresTheStoredCell_SoTheNextVisitFindsNoCrate()
    {
        using var w = new IncidentTestWorld("inc_luggage_leave");
        var a = w.OnFoot("Ada");
        string station = Board(w, a);
        string id = w.Server.StartIncidentForTest(a, "lost_luggage")!;
        var scene = w.Server.LuggageSceneForTest(id)!.Value;

        w.Server.LeaveStation("Ada"); // the station world is dropped at once — the end runs without it
        w.Server.TickIncidentsForTest();
        Assert.Empty(w.Server.OpenIncidentsForTest);

        w.Server.Travel("Ada", station);
        Assert.True(w.Server.InStation("Ada"));
        Assert.Equal("air", Block(w, scene.Cell));
        Assert.DoesNotContain(w.Server.Containers, c => c.Id == scene.ContainerId);
    }

    [Fact]
    public void SomethingStashedInTheSuitcase_IsDroppedThere_NotLost()
    {
        using var w = new IncidentTestWorld("inc_luggage_stash");
        var a = w.OnFoot("Ada");
        Board(w, a);
        string id = w.Server.StartIncidentForTest(a, "lost_luggage")!;
        var scene = w.Server.LuggageSceneForTest(id)!.Value;
        a.State.Inventory.Add("iron_plate", 3, 64);
        a.State.Position = new Vector3f(scene.Cell.X + 0.5f, scene.Cell.Y, scene.Cell.Z + 4.5f);
        w.Server.DepositToContainer("Ada", scene.ContainerId);
        Assert.Contains(w.Server.Containers.Single(c => c.Id == scene.ContainerId).Items, s => s.Item == "iron_plate");

        w.Server.EndIncidentForTest(id, completed: false);

        Assert.Equal("air", Block(w, scene.Cell));
        Assert.Contains(w.Server.DropPackets, p => p.Items.Any(s => s.Item == "iron_plate" && s.Count == 3));
    }

    [Fact]
    public void NotAboardADerelict()
    {
        using var w = new IncidentTestWorld("inc_luggage_derelict", c => c.World.Derelicts = Frequency.Normal);
        var a = w.OnFoot("Ada");
        string derelict = DerelictPlacer.BodyId(w.Server.Galaxy.FindBody(a.CurrentLocationId)!.SystemId, 0);
        w.Server.Travel("Ada", derelict);
        Assert.True(w.Server.InStation("Ada"));

        Assert.Null(w.Server.StartIncidentForTest(a, "lost_luggage"));
        Assert.Empty(w.Server.OpenIncidentsForTest);
    }

    [Fact]
    public void NotAboardAPlayerBuiltStation()
    {
        using var w = new IncidentTestWorld("inc_luggage_pstation");
        var a = w.OnFoot("Ada");
        string station = CommissionStation(w, a);
        w.Server.Travel("Ada", station);
        Assert.True(w.Server.InStation("Ada"));

        Assert.Null(w.Server.StartIncidentForTest(a, "lost_luggage"));
        Assert.Empty(w.Server.OpenIncidentsForTest);
    }

    /// <summary>Boards the start system's trading station (not a derelict); returns its id.</summary>
    private static string Board(IncidentTestWorld w, PlayerSession s)
    {
        string system = w.Server.Galaxy.FindBody(w.Server.Metadata.ActiveLocationId)!.SystemId;
        string id = w.Server.Galaxy.Systems.First(x => x.Id == system).Bodies
            .First(b => b.Kind == CelestialKind.SpaceStation && !DerelictPlacer.IsDerelictId(b.Id)).Id;
        w.Server.Travel(s.State.PlayerId, id);
        Assert.True(w.Server.InStation(s.State.PlayerId));
        return id;
    }

    /// <summary>A minimal player station (core, a short hull, an airlock door), commissioned in flight.</summary>
    private static string CommissionStation(IncidentTestWorld w, PlayerSession pilot)
    {
        string playerId = pilot.State.PlayerId;
        w.Fly(pilot);
        pilot.State.InEva = true;
        pilot.State.InstantBuild = true;
        w.Server.DeployStationCoreForTest(playerId);
        string id = w.Server.OwnedStationIdForTest(playerId)!;
        for (int i = 1; i <= 11; i++)
        {
            w.Server.HandleStructureEditForTest(playerId,
                new StructureEditIntent { StructureId = id, X = i, Y = 0, Z = 0, Mine = false, ItemKey = "iron_wall" });
        }

        w.Server.HandleStructureEditForTest(playerId,
            new StructureEditIntent { StructureId = id, X = 0, Y = 1, Z = 0, Mine = false, ItemKey = "door_slide" });
        Assert.True(w.Server.StationIsBoardableForTest(id));
        return id;
    }

    private static void StandBy(PlayerSession s, Vector3f at) => s.State.Position = new Vector3f(at.X + 1f, at.Y, at.Z);

    private static string Block(IncidentTestWorld w, Vector3i cell)
    {
        var id = w.Server.World.GetBlock(cell);
        return id.IsAir ? "air" : IncidentTestWorld.Content.BlockById(id)?.Key ?? "?";
    }
}
