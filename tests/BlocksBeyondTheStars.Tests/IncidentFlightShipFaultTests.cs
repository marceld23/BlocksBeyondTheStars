// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4155 — the drive failure: only in a calm flight (it asks for the hold), the drive goes down for the lead with the Start
/// Sequence open; a reminder with a button opens it again; jumps are refused while it is down; a played run pays, VEGA's
/// emergency start after two failures does not; the Start Sequence joins the DataQubes once; leaving the flight ends it.
/// </summary>
public sealed class IncidentFlightShipFaultTests
{
    private static (IncidentTestWorld W, PlayerSession S, string Id) Started(string name)
    {
        var w = new IncidentTestWorld(name);
        var s = w.OnFoot("Ada");
        w.Fly(s);
        string? id = w.Server.StartIncidentForTest(s, SvGameServer.ShipFaultKey);
        Assert.NotNull(id);
        return (w, s, id!);
    }

    private static void Result(IncidentTestWorld w, PlayerSession s, string id, bool completed = false, bool skip = false)
        => w.Server.StoryMinigameResultForTest(s, new StoryMinigameResultIntent
        {
            Game = SvGameServer.StartSequenceGame,
            Context = IncidentWire.MinigameContextPrefix + id,
            Completed = completed,
            Skip = skip,
        });

    private static IncidentState LastEffect(IncidentTestWorld w, PlayerSession s) => w.Transport.To<IncidentState>(s).Last();

    [Fact]
    public void TheStart_HoldsTheFlight_DriveDown_StartSequenceOpen()
    {
        var (w, s, id) = Started("inc_fault_start");
        using var _ = w;

        var inc = Assert.Single(w.Server.OpenIncidentsForTest);
        Assert.True(inc.HoldsFlight);
        Assert.Single(w.Transport.Lines(s, SvGameServer.ShipFaultStartLine));
        Assert.Equal(SvGameServer.ShipFaultChip, inc.ChipKey);
        var open = Assert.Single(w.Transport.To<StoryMinigameStart>(s));
        Assert.Equal((SvGameServer.StartSequenceGame, IncidentWire.MinigameContextPrefix + id), (open.Game, open.Context));
        var on = LastEffect(w, s);
        Assert.Equal((id, IncidentEffects.ShipFault, true), (on.Id, on.Kind, on.Active));
    }

    [Fact]
    public void NotACalmFlight_NothingStarts_NothingIsSaid()
    {
        using var w = new IncidentTestWorld("inc_fault_not_calm");
        var s = w.OnFoot("Ada");
        w.Fly(s);
        w.Server.FlightInstanceForTest(s)!.HunterShuttleId = "test_shuttle";

        Assert.Null(w.Server.StartIncidentForTest(s, SvGameServer.ShipFaultKey));

        Assert.Empty(w.Server.OpenIncidentsForTest);
        Assert.Empty(w.Transport.Lines(s, SvGameServer.ShipFaultStartLine));
        Assert.Empty(w.Transport.To<IncidentState>(s));
    }

    [Fact]
    public void APlayedRun_DriveOn_PaysOnce_UnlocksTheGameOnce_ReleasesTheHold()
    {
        var (w, s, id) = Started("inc_fault_played");
        using var _ = w;
        var inc = w.Server.OpenIncidentsForTest.Single();
        int knowledge = s.State.KnowledgePoints;

        Result(w, s, id, completed: true);

        Assert.Single(w.Transport.Lines(s, SvGameServer.ShipFaultDoneLine));
        Assert.Equal(knowledge + 2, s.State.KnowledgePoints);
        Assert.Equal(1, s.State.StepProgress["incident:ship_fault"]);
        var off = LastEffect(w, s);
        Assert.Equal((id, IncidentEffects.ShipFault, false), (off.Id, off.Kind, off.Active));
        Assert.Contains(SvGameServer.StartSequenceGame, s.State.UnlockedGames);
        Assert.Single(w.Transport.To<GameUnlocks>(s), u => u.Unlocked.Contains(SvGameServer.StartSequenceGame));
        Assert.Single(w.Transport.Lines(s, SvGameServer.ShipFaultUnlockedLine));
        Assert.Empty(w.Server.OpenIncidentsForTest);
        Assert.False(inc.HoldsFlight);

        // A second failure later: paid again, but the game is already in the collection — nothing more is unlocked.
        string? second = w.Server.StartIncidentForTest(s, SvGameServer.ShipFaultKey);
        Assert.NotNull(second);
        Result(w, s, second!, completed: true);

        Assert.Equal(knowledge + 4, s.State.KnowledgePoints);
        Assert.Single(w.Transport.To<GameUnlocks>(s), u => u.Unlocked.Contains(SvGameServer.StartSequenceGame));
        Assert.Single(w.Transport.Lines(s, SvGameServer.ShipFaultUnlockedLine));
    }

    [Fact]
    public void TheEmergencyStart_AfterTwoFailures_EndsIt_WithoutKnowledge_ButUnlocks()
    {
        var (w, s, id) = Started("inc_fault_skip");
        using var _ = w;
        int knowledge = s.State.KnowledgePoints;

        Result(w, s, id, skip: true); // too early — ignored
        Assert.Single(w.Server.OpenIncidentsForTest);
        Result(w, s, id);
        Result(w, s, id);
        Result(w, s, id, skip: true);

        Assert.Single(w.Transport.Lines(s, SvGameServer.ShipFaultDoneSkipLine));
        Assert.Empty(w.Transport.Lines(s, SvGameServer.ShipFaultDoneLine));
        Assert.Equal(knowledge, s.State.KnowledgePoints);
        Assert.Contains(SvGameServer.StartSequenceGame, s.State.UnlockedGames);
        Assert.False(LastEffect(w, s).Active);
        Assert.Empty(w.Server.OpenIncidentsForTest);
    }

    [Fact]
    public void TheReminder_ComesAfterFortySeconds_AndItsButtonOpensTheGameAgain()
    {
        var (w, s, id) = Started("inc_fault_remind");
        using var _ = w;

        w.Server.AdvanceUptimeForTest(SvGameServer.ShipFaultRemindSeconds - 2);
        w.Server.TickIncidentsForTest();
        Assert.Empty(w.Transport.Lines(s, SvGameServer.ShipFaultRemindLine));

        w.Server.AdvanceUptimeForTest(3);
        w.Server.TickIncidentsForTest();
        var line = Assert.Single(w.Transport.Lines(s, SvGameServer.ShipFaultRemindLine));
        var button = Assert.Single(line.Choices);
        Assert.True(ShipAiChoices.TryDecode(button, out string label, out string action, out string pack, out string choice));
        Assert.Equal((SvGameServer.ShipFaultRestartLabel, IncidentWire.ChoiceAction, id, SvGameServer.ShipFaultRestartChoice), (label, action, pack, choice));

        w.Deliver(s, new StoryPackIntent { Action = IncidentWire.ChoiceAction, PackId = id, ChapterId = choice });

        Assert.Equal(2, w.Transport.To<StoryMinigameStart>(s).Count(m => m.Game == SvGameServer.StartSequenceGame));
        Assert.Single(w.Server.OpenIncidentsForTest);
    }

    [Fact]
    public void WhileTheDriveIsDown_HyperjumpBodyJumpAndWormhole_AreRefused()
    {
        var (w, s, id) = Started("inc_fault_jumps");
        using var _ = w;
        string pid = s.State.PlayerId;
        string? instance = w.Server.SpaceInstanceIdForTest(pid);
        var galaxy = w.Server.Galaxy;
        string system = galaxy.FindBody(s.CurrentLocationId)!.SystemId;
        var otherSystem = galaxy.Systems.First(x => x.Id != system);
        var otherBody = galaxy.AllBodies().First(b => b.SystemId == system && b.Id != s.CurrentLocationId && !string.IsNullOrEmpty(b.PlanetType));

        w.Server.HyperjumpToSystem(pid, otherSystem.Id);
        w.Server.TraverseWormhole(pid, "no_such_rift");
        w.Deliver(s, new TravelIntent { DestinationBodyId = otherBody.Id });

        Assert.Equal(3, Refusals(w, s).Count(r => r == SvGameServer.ShipFaultNoJumpReason));
        Assert.Equal(instance, w.Server.SpaceInstanceIdForTest(pid));
        Assert.Single(w.Server.OpenIncidentsForTest);

        Result(w, s, id, completed: true);
        w.Server.TraverseWormhole(pid, "no_such_rift");
        Assert.Equal(3, Refusals(w, s).Count(r => r == SvGameServer.ShipFaultNoJumpReason)); // the drive runs: the usual answer
    }

    [Fact]
    public void LeavingTheFlight_EndsIt_AndSwitchesTheDriveEffectOff()
    {
        var (w, s, id) = Started("inc_fault_leave");
        using var _ = w;
        int knowledge = s.State.KnowledgePoints;
        var inc = w.Server.OpenIncidentsForTest.Single();

        w.Server.LeaveSpace(s.State.PlayerId);
        w.Server.TickIncidentsForTest();

        Assert.Empty(w.Server.OpenIncidentsForTest);
        Assert.False(inc.HoldsFlight);
        var off = LastEffect(w, s);
        Assert.Equal((id, IncidentEffects.ShipFault, false), (off.Id, off.Kind, off.Active));
        Assert.Equal(knowledge, s.State.KnowledgePoints);
    }

    [Fact]
    public void TheLeadLeaving_EndsIt_EvenWhileAnotherPilotStaysInTheFlight()
    {
        using var w = new IncidentTestWorld("inc_fault_lead_leaves");
        var s = w.OnFoot("Ada");
        var other = w.OnFoot("Bo");
        w.Fly(s);
        w.Fly(other);
        Assert.NotNull(w.Server.StartIncidentForTest(s, SvGameServer.ShipFaultKey));

        w.Server.LeaveSpace(s.State.PlayerId);
        w.Server.TickIncidentsForTest();

        Assert.Empty(w.Server.OpenIncidentsForTest);
        Assert.False(LastEffect(w, s).Active);
    }

    private static System.Collections.Generic.List<string> Refusals(IncidentTestWorld w, PlayerSession s)
        => w.Transport.To<ActionRejected>(s).Select(r => r.Reason).ToList();
}
