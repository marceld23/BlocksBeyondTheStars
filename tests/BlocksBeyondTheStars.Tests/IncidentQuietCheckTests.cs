// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.Story;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4152 — the quiet check: no incident starts while the player is in danger, in a staged moment, in the basic training,
/// right after story progress, in Creative mode, on an Off world or somewhere an incident does not belong. One case per
/// condition: everything else quiet, that one condition set, the check names it.
/// </summary>
public sealed class IncidentQuietCheckTests
{
    [Theory]
    [InlineData("observing")]
    [InlineData("placement")]
    [InlineData("otherside")]
    [InlineData("dead")]
    [InlineData("rule_off")]
    [InlineData("creative")]
    [InlineData("combat")]
    [InlineData("hostile")]
    [InlineData("falling")]
    [InlineData("health")]
    [InlineData("oxygen")]
    [InlineData("cutscene")]
    [InlineData("transit")]
    [InlineData("story")]
    [InlineData("place")]
    public void OnFoot_EachConditionAlone_KeepsIncidentsAway(string condition)
    {
        using var w = new IncidentTestWorld("inc_quiet_" + condition);
        var s = w.OnFoot("Ada");
        Assert.True(w.Server.IncidentAllowedForTest(s, out string before), "not quiet to begin with: " + before);

        SetUp(w, s, condition);

        Assert.False(w.Server.IncidentAllowedForTest(s, out string reason));
        Assert.Equal(condition, reason);
        w.Server.SetIncidentRollForTest(s, w.Server.UptimeForTest);
        w.Server.TickIncidentsForTest();
        Assert.Empty(w.Server.OpenIncidentsForTest);
    }

    private static void SetUp(IncidentTestWorld w, PlayerSession s, string condition)
    {
        double now = w.Server.UptimeForTest;
        switch (condition)
        {
            case "observing": s.Spectating = true; break;
            case "placement": s.InJoinPlacement = true; break;
            case "otherside": s.OtherSide = true; break;
            case "dead": s.Respawn.RespawnChoiceDeadline = now + 30; break;
            case "rule_off": SetRule(w, "Off"); break;
            case "creative": s.State.ModeOverride = PlayerModeOverride.Creative; break;
            case "combat": s.Bandit.BanditDemandId = 7; break;
            case "hostile": w.Server.SpawnPlanetEnemyAtForTest(new Vector3f(s.State.Position.X + 3f, s.State.Position.Y, s.State.Position.Z)); break;
            case "falling":
                s.LastMoveAt = now;
                s.VerticalSpeed = -20f;
                break;
            case "health": s.State.Health = 20f; break;
            case "oxygen": s.State.Oxygen = 10f; break;
            case "cutscene": s.Story.CutsceneLastSentAt = now - 10; break;
            case "transit": s.Transit.AutomaticTransit = true; break;
            case "story": w.Server.RaiseGameEventForTest(s, GameEventKeys.MissionAccepted, "board_1"); break; // the hook stamps it
            case "place": s.CurrentLocationId = "nowhere_body"; break;
            default: throw new ArgumentOutOfRangeException(nameof(condition), condition, null);
        }
    }

    private static void SetRule(IncidentTestWorld w, string word)
    {
        var admin = w.OnFoot("Admin" + Guid.NewGuid().ToString("N").Substring(0, 6));
        admin.State.Role = PlayerRole.WorldAdmin;
        w.Deliver(admin, new SetWorldRulesIntent { Incidents = word });
    }

    [Fact]
    public void TheBasicTraining_KeepsIncidentsAway()
    {
        using var w = new IncidentTestWorld("inc_quiet_tutorial", c =>
        {
            c.Rules.TutorialPolicy = TutorialPolicy.Auto;
            c.Rules.StoryId = string.Empty; // the default story and its packs, the basic training among them
        });
        w.Server.HandlePayloadForTest(1, NetCodec.Encode(new JoinRequest
        {
            ContentFingerprint = TestJoin.Fingerprint,
            PlayerName = "Newcomer",
            Features = new[] { ClientFeatures.Packs1, ClientFeatures.Cutscenes1, ClientFeatures.Choices1 },
        })); // the real join starts the training
        var s = w.Server.Sessions[1];
        w.Server.AdvanceUptimeForTest(1000);
        s.Story.CutsceneQueue.Clear();
        s.Story.CutsceneLastSentAt = double.NegativeInfinity;
        s.Incidents.LastStoryProgressAt = double.NegativeInfinity;

        Assert.False(w.Server.IncidentAllowedForTest(s, out string reason));
        Assert.Equal("tutorial", reason);
    }

    [Fact]
    public void StoryProgress_WaitsFiveMinutes()
    {
        using var w = new IncidentTestWorld("inc_quiet_story_wait");
        var s = w.OnFoot("Ada");
        w.Server.RaiseGameEventForTest(s, GameEventKeys.LoreRead, "observatory");
        Assert.False(w.Server.IncidentAllowedForTest(s, out _));

        w.Server.AdvanceUptimeForTest(SvGameServer.IncidentStoryQuietSeconds + 1);

        Assert.True(w.Server.IncidentAllowedForTest(s, out string reason), reason);
    }

    [Theory]
    [InlineData("flight_hostile")]
    [InlineData("flight_ambush")]
    [InlineData("flight_boss")]
    [InlineData("echo")]
    [InlineData("eva")]
    public void InFlight_EachConditionAlone_KeepsIncidentsAway(string condition)
    {
        using var w = new IncidentTestWorld("inc_quiet_" + condition);
        var s = w.OnFoot("Pilot");
        w.Fly(s);
        var instance = w.Server.FlightInstanceForTest(s);
        Assert.NotNull(instance);
        Assert.Equal(IncidentPlaceKind.Flight, w.Server.IncidentPlaceForTest(s).Kind);
        Assert.True(w.Server.IncidentAllowedForTest(s, out string before), "not quiet to begin with: " + before);

        switch (condition)
        {
            case "flight_hostile": instance!.Entities.Add(new CombatEntity { Id = "test_hostile", Hostile = true }); break;
            case "flight_ambush": instance!.HunterShuttleId = "test_shuttle"; break;
            case "flight_boss": instance!.BossArrivalAt = w.Server.UptimeForTest + 100; break;
            case "echo": instance!.EchoCallSince = w.Server.UptimeForTest; break;
            case "eva": s.State.InEva = true; break;
            default: throw new ArgumentOutOfRangeException(nameof(condition), condition, null);
        }

        Assert.False(w.Server.IncidentAllowedForTest(s, out string reason));
        Assert.Equal(condition, reason);
    }

    [Fact]
    public void ABanditShipInTheFlight_KeepsIncidentsAway()
    {
        using var w = new IncidentTestWorld("inc_quiet_bandit");
        var s = w.OnFoot("Pilot");
        w.Fly(s);
        w.Server.SpawnBanditShipForTest("Pilot");

        Assert.False(w.Server.IncidentAllowedForTest(s, out string reason));
        Assert.Contains(reason, new[] { "flight_ambush", "flight_hostile" });
    }
}
