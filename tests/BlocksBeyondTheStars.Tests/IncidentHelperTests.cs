// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Story;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4152 — what the incidents' handlers call, driven through a test-only handler: the shared map marker and the objective
/// row (lowest rank), the reward (once per player, the counter, the <c>incident:done</c> event), the minigame channel (offer,
/// done, failed tries, the skip after two, a result nobody asked for, the note key untouched), and the generic cleanup when
/// everyone left the place.
/// </summary>
public sealed class IncidentHelperTests
{
    [Fact]
    public void ASite_IsAMarkerForEveryoneThere_AndTheRowIsTheLowestRank()
    {
        using var w = new IncidentTestWorld("inc_site");
        var a = w.OnFoot("Ada");
        var b = w.OnFoot("Bo");
        var probe = new IncidentProbe();
        var at = new Vector3f(a.State.Position.X + 20f, a.State.Position.Y, a.State.Position.Z);
        var inc = w.Server.StartTestIncidentForTest(a, IncidentProbe.Definition(), probe.Handler((lead, i) =>
        {
            w.Server.SetIncidentSite(i, at, "incident.test_probe.marker");
            w.Server.SetIncidentObjective(i, "incident.test_probe.row", "here");
            return true;
        }))!;

        string markerId = "incident:" + inc.Id;
        Assert.Contains(w.Server.VisibleMarkersForTest("Ada"), m => m.Id == markerId);
        Assert.Contains(w.Server.VisibleMarkersForTest("Bo"), m => m.Id == markerId);
        Assert.Equal("incident.test_probe.row", w.Server.ObjectiveKeyForTest("Bo"));
        Assert.Equal(ObjectiveSources.Incident, w.Server.ObjectiveSourceForTest("Bo"));
        Assert.Equal(ObjectiveSources.Incident, w.Transport.To<ShipAiLine>(b).Last().ObjectiveSource); // the chip went out

        w.Server.ClearIncidentSite(inc);
        Assert.DoesNotContain(w.Server.VisibleMarkersForTest("Ada"), m => m.Id == markerId);

        w.Server.EndIncidentForTest(inc.Id, completed: false);
        Assert.NotEqual("incident.test_probe.row", w.Server.ObjectiveKeyForTest("Ada"));
        Assert.Equal(new[] { false }, probe.Ends);
    }

    [Fact]
    public void TheReward_PaysOncePerPlayer_CountsUp_AndRaisesTheEvent()
    {
        using var w = new IncidentTestWorld("inc_reward");
        var a = w.OnFoot("Ada");
        var events = new EventRecorder();
        w.Server.AddGameEventListener(GameEventKeys.IncidentDone, events);
        var inc = w.Server.StartTestIncidentForTest(a, IncidentProbe.Definition(), new IncidentProbe().Handler((_, _) => true))!;
        int knowledge = a.State.KnowledgePoints;
        int plates = a.State.Inventory.CountOf("iron_plate");

        Assert.True(w.Server.IncidentReward(inc, a, 2, new[] { new ItemAmount("iron_plate", 3) }));
        Assert.False(w.Server.IncidentReward(inc, a, 2, new[] { new ItemAmount("iron_plate", 3) }));

        Assert.Equal(knowledge + 2, a.State.KnowledgePoints);
        Assert.Equal(plates + 3, a.State.Inventory.CountOf("iron_plate"));
        Assert.Equal(1, a.State.StepProgress["incident:test_probe"]);
        Assert.Equal(new[] { ("Ada", "test_probe") }, events.Seen);
        Assert.Contains("@srv.incident.reward:2", w.Transport.TextsTo(a));
    }

    [Fact]
    public void TheRewardNearby_PaysThePlayersInRange()
    {
        using var w = new IncidentTestWorld("inc_reward_near");
        var a = w.OnFoot("Ada");
        var b = w.OnFoot("Bo");
        b.State.Position = new Vector3f(a.State.Position.X + 60f, a.State.Position.Y, a.State.Position.Z);
        var inc = w.Server.StartTestIncidentForTest(a, IncidentProbe.Definition(), new IncidentProbe().Handler((_, _) => true))!;
        int ka = a.State.KnowledgePoints, kb = b.State.KnowledgePoints;

        Assert.Equal(1, w.Server.IncidentRewardNearby(inc, a.State.Position, 16f, 1));

        Assert.Equal(ka + 1, a.State.KnowledgePoints);
        Assert.Equal(kb, b.State.KnowledgePoints);
    }

    [Fact]
    public void TheMinigame_OpensInStoryMode_CountsFailures_AndTakesASkipOnlyAfterTwo()
    {
        using var w = new IncidentTestWorld("inc_minigame");
        var a = w.OnFoot("Ada");
        var probe = new IncidentProbe();
        var inc = w.Server.StartTestIncidentForTest(a, IncidentProbe.Definition(), probe.Handler((lead, i) =>
        {
            w.Server.OpenIncidentMinigame(i, lead, "start_sequence");
            return true;
        }))!;
        string context = IncidentWire.MinigameContextPrefix + inc.Id;
        var start = w.Transport.To<StoryMinigameStart>(a).Last();
        Assert.Equal(("start_sequence", context, 0), (start.Game, start.Context, start.Failures));

        Result(w, a, "start_sequence", "incident:inc999", completed: true); // an incident nobody opened
        Result(w, a, "note_key", context, completed: true);                  // another game than the one opened
        Result(w, a, "start_sequence", context, skip: true);                  // a skip before the tries are up
        Assert.Empty(probe.Minigames);

        Result(w, a, "start_sequence", context, completed: false);
        Assert.Equal(1, w.Transport.To<StoryMinigameStart>(a).Last().Failures);
        Result(w, a, "start_sequence", context, completed: false);
        Assert.Equal(2, w.Server.IncidentMinigameFailuresForTest(inc.Id, a));
        Assert.Empty(probe.Minigames);

        Result(w, a, "start_sequence", context, skip: true);
        Assert.Equal(new[] { (a, true) }, probe.Minigames);
        Assert.Equal(-1, w.Server.IncidentMinigameFailuresForTest(inc.Id, a)); // the offer is spent

        Result(w, a, "start_sequence", context, completed: true);
        Assert.Single(probe.Minigames); // no second payout of a spent offer
    }

    [Fact]
    public void ACompletedMinigame_CallsTheHandler()
    {
        using var w = new IncidentTestWorld("inc_minigame_done");
        var a = w.OnFoot("Ada");
        var probe = new IncidentProbe();
        var inc = w.Server.StartTestIncidentForTest(a, IncidentProbe.Definition(), probe.Handler((lead, i) =>
        {
            w.Server.OpenIncidentMinigame(i, lead, "start_sequence");
            return true;
        }))!;

        Result(w, a, "start_sequence", IncidentWire.MinigameContextPrefix + inc.Id, completed: true);

        Assert.Equal(new[] { (a, false) }, probe.Minigames);
    }

    [Fact]
    public void TheNoteKeyPath_StillIgnoresARunItDidNotOpen()
    {
        using var w = new IncidentTestWorld("inc_notekey");
        var a = w.OnFoot("Ada");
        int before = w.Transport.To<StoryMinigameStart>(a).Count;

        Result(w, a, "note_key", "song_disc_red", completed: false);

        Assert.Equal(before, w.Transport.To<StoryMinigameStart>(a).Count); // no re-send: the note key opened nothing
    }

    [Fact]
    public void EveryoneLeaving_EndsIt_AndTakesAwayItsNpcsObjectsAndEffects()
    {
        using var w = new IncidentTestWorld("inc_cleanup");
        var a = w.OnFoot("Ada");
        string body = a.CurrentLocationId;
        var probe = new IncidentProbe();
        var pos = a.State.Position;
        var inc = w.Server.StartTestIncidentForTest(a, IncidentProbe.Definition(), probe.Handler((lead, i) =>
        {
            w.Server.IncidentNpc(i, "settler", "settlers", new Vector3f(pos.X + 4f, pos.Y, pos.Z), name: "Pip", look: IncidentWire.TumbliLook);
            var cells = new List<(Vector3i, string, int)> { (new Vector3i(0, 0, 0), "iron_wall", 0), (new Vector3i(1, 0, 0), "iron_wall", 0) };
            Assert.True(w.Server.PlaceIncidentObject(i, "crate", new Vector3i((int)pos.X + 6, (int)pos.Y, (int)pos.Z), cells));
            w.Server.SetIncidentEffect(i, lead, IncidentEffects.Starfall, true);
            return true;
        }))!;
        string owner = SvGameServer.IncidentObjectPrefix + inc.Id + ":crate";
        Assert.Contains(w.Server.NpcRosterForTest(), n => n.Name == "Pip");
        Assert.Contains(owner, w.Server.PlacedHullOwnersForTest());
        Assert.Contains(w.Transport.To<LandedShipState>(a), m => m.PlayerId == owner && !m.Removed);

        w.Fly(a);
        w.Server.TickIncidentsForTest();

        Assert.Empty(w.Server.OpenIncidentsForTest);
        Assert.Equal(new[] { false }, probe.Ends);
        Assert.True(w.Server.ActivateWorldForTest(body));
        Assert.DoesNotContain(w.Server.NpcRosterForTest(), n => n.Name == "Pip");
        Assert.DoesNotContain(owner, w.Server.PlacedHullOwnersForTest());
        var off = w.Transport.To<IncidentState>(a).Last();
        Assert.Equal((inc.Id, IncidentEffects.Starfall, false), (off.Id, off.Kind, off.Active));
    }

    [Fact]
    public void AnIncidentObject_IsNeverAShipToStandIn()
    {
        using var w = new IncidentTestWorld("inc_object_aboard");
        var a = w.OnFoot("Ada");
        var pos = a.State.Position;
        var origin = new Vector3i((int)pos.X + 10, (int)pos.Y, (int)pos.Z);
        var cells = new List<(Vector3i, string, int)>();
        for (int x = 0; x < 3; x++)
        {
            for (int z = 0; z < 3; z++)
            {
                cells.Add((new Vector3i(x, 0, z), "iron_wall", 0));
            }
        }

        Assert.NotNull(w.Server.StartTestIncidentForTest(a, IncidentProbe.Definition(), new IncidentProbe().Handler((_, i) =>
            w.Server.PlaceIncidentObject(i, "pad", origin, cells))));

        Assert.False(w.Server.ShipInteriorContainsCellForTest(origin.X + 1, origin.Y + 1, origin.Z + 1));
    }

    [Fact]
    public void AFalseStart_LeavesNothingBehind()
    {
        using var w = new IncidentTestWorld("inc_false_start");
        var a = w.OnFoot("Ada");
        var pos = a.State.Position;

        var inc = w.Server.StartTestIncidentForTest(a, IncidentProbe.Definition(), new IncidentProbe().Handler((_, i) =>
        {
            w.Server.IncidentNpc(i, "settler", "settlers", pos, name: "Ghost");
            return false;
        }));

        Assert.Null(inc);
        Assert.Empty(w.Server.OpenIncidentsForTest);
        Assert.DoesNotContain(w.Server.NpcRosterForTest(), n => n.Name == "Ghost");
    }

    private static void Result(IncidentTestWorld w, PlayerSession who, string game, string context, bool completed = false, bool skip = false)
        => w.Server.StoryMinigameResultForTest(who, new StoryMinigameResultIntent { Game = game, Context = context, Completed = completed, Skip = skip });
}

/// <summary>Records the <c>incident:done</c> events the server raised (player name, argument).</summary>
file sealed class EventRecorder : IGameEventListener
{
    public List<(string Player, string Arg)> Seen { get; } = new();

    public void OnGameEvent(PlayerSession actor, string key, string arg, int amount) => Seen.Add((actor.State.Name, arg));
}
