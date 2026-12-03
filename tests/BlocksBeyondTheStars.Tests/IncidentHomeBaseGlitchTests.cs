// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4167 — a glitch in the base core: only in the zone of an own or allied base; "fix it" opens the Circuit Weaver for a
/// player in the zone, a solved run pays the knowledge once, a skip after two failed tries pays nothing; "later" and walking
/// away end it without a trace; nothing in the world changes.
/// </summary>
public sealed class IncidentHomeBaseGlitchTests
{
    private const int CoreY = 200;

    [Fact]
    public void OutsideEveryBase_ItDoesNotStart()
    {
        using var w = new IncidentTestWorld("inc_glitch_nobase");
        var a = w.OnFoot("Ada");

        Assert.Null(w.Server.StartIncidentForTest(a, "base_glitch"));
    }

    [Fact]
    public void InTheOwnBase_VegaReportsItWithTwoButtons_AndTheRowAppears()
    {
        using var w = new IncidentTestWorld("inc_glitch_start");
        var a = w.OnFoot("Ada");
        FoundBase(w, a);
        string baseName = w.Server.BaseSnapshots.Single().Name;

        string id = w.Server.StartIncidentForTest(a, "base_glitch")!;

        Assert.NotNull(id);
        var line = Assert.Single(w.Transport.Lines(a, SvGameServer.BaseGlitchStartLine));
        Assert.Equal(baseName, line.LineArg);
        Assert.Equal(new[] { "fix", "later" }, line.Choices.Select(c =>
        {
            Assert.True(ShipAiChoices.TryDecode(c, out _, out string action, out string pack, out string choice));
            Assert.Equal((IncidentWire.ChoiceAction, id), (action, pack));
            return choice;
        }));
        Assert.Equal(SvGameServer.BaseGlitchChip, w.Server.ObjectiveKeyForTest("Ada"));
    }

    [Fact]
    public void AStrangersBase_DoesNotCount_AnAllysDoes()
    {
        using var w = new IncidentTestWorld("inc_glitch_ally");
        var a = w.OnFoot("Ada");
        var b = w.OnFoot("Bo");
        var core = FoundBase(w, a);
        b.State.Position = new Vector3f(core.X - 3.5f, core.Y, core.Z + 0.5f);

        Assert.Null(w.Server.StartIncidentForTest(b, "base_glitch"));

        w.Server.RequestAllianceForTest("Ada", "Bo");
        w.Server.RespondAllianceForTest("Bo", "Ada", accept: true);

        Assert.NotNull(w.Server.StartIncidentForTest(b, "base_glitch"));
    }

    [Fact]
    public void Fix_OpensTheCircuitWeaver_OnlyInsideTheZone()
    {
        using var w = new IncidentTestWorld("inc_glitch_fix");
        var a = w.OnFoot("Ada");
        var core = FoundBase(w, a);
        string id = w.Server.StartIncidentForTest(a, "base_glitch")!;

        a.State.Position = new Vector3f(core.X + WorldConstants.BaseZoneRadius + 3.5f, core.Y, core.Z + 0.5f); // beyond the zone
        Choose(w, a, id, "fix");
        Assert.Single(w.Transport.Lines(a, SvGameServer.BaseGlitchInZoneLine));
        Assert.DoesNotContain(w.Transport.To<StoryMinigameStart>(a), m => m.Context == IncidentWire.MinigameContextPrefix + id);

        a.State.Position = new Vector3f(core.X + 2.5f, core.Y, core.Z + 0.5f);
        Choose(w, a, id, "fix");
        var start = w.Transport.To<StoryMinigameStart>(a).Last();
        Assert.Equal((SvGameServer.BaseGlitchGame, IncidentWire.MinigameContextPrefix + id, 0), (start.Game, start.Context, start.Failures));
    }

    [Fact]
    public void ASolvedRun_PaysTheKnowledgeOnce_AndChangesNothingInTheWorld()
    {
        using var w = new IncidentTestWorld("inc_glitch_done");
        var a = w.OnFoot("Ada");
        FoundBase(w, a);
        int blocksBefore = w.Transport.To<BlockChanged>(a).Count;
        int knowledge = a.State.KnowledgePoints;
        string id = w.Server.StartIncidentForTest(a, "base_glitch")!;
        Choose(w, a, id, "fix");

        Result(w, a, id, completed: true);

        Assert.Single(w.Transport.Lines(a, SvGameServer.BaseGlitchDoneLine));
        Assert.Equal(knowledge + 2, a.State.KnowledgePoints);
        Assert.Equal(1, a.State.StepProgress["incident:base_glitch"]);
        Assert.Empty(w.Server.OpenIncidentsForTest);

        Result(w, a, id, completed: true); // a late second result pays nothing
        Assert.Equal(knowledge + 2, a.State.KnowledgePoints);
        Assert.Equal(blocksBefore, w.Transport.To<BlockChanged>(a).Count); // no lamp, door or device was touched
    }

    [Fact]
    public void ASkipAfterTwoFailedTries_VegaFixesIt_AndNothingIsPaid()
    {
        using var w = new IncidentTestWorld("inc_glitch_skip");
        var a = w.OnFoot("Ada");
        FoundBase(w, a);
        int knowledge = a.State.KnowledgePoints;
        string id = w.Server.StartIncidentForTest(a, "base_glitch")!;
        Choose(w, a, id, "fix");

        Result(w, a, id, completed: false);
        Result(w, a, id, completed: false);
        Result(w, a, id, skip: true);

        Assert.Single(w.Transport.Lines(a, SvGameServer.BaseGlitchSkipLine));
        Assert.Empty(w.Transport.Lines(a, SvGameServer.BaseGlitchDoneLine));
        Assert.Equal(knowledge, a.State.KnowledgePoints);
        Assert.False(a.State.StepProgress.ContainsKey("incident:base_glitch"));
        Assert.Empty(w.Server.OpenIncidentsForTest);
    }

    [Fact]
    public void Later_EndsItWithoutATrace()
    {
        using var w = new IncidentTestWorld("inc_glitch_later");
        var a = w.OnFoot("Ada");
        FoundBase(w, a);
        int knowledge = a.State.KnowledgePoints;
        string id = w.Server.StartIncidentForTest(a, "base_glitch")!;

        Choose(w, a, id, "later");

        Assert.Single(w.Transport.Lines(a, SvGameServer.BaseGlitchLaterLine));
        Assert.Empty(w.Server.OpenIncidentsForTest);
        Assert.NotEqual(SvGameServer.BaseGlitchChip, w.Server.ObjectiveKeyForTest("Ada"));
        Assert.Equal(knowledge, a.State.KnowledgePoints);
        Assert.DoesNotContain(w.Transport.To<StoryMinigameStart>(a), m => m.Context == IncidentWire.MinigameContextPrefix + id);
    }

    [Fact]
    public void LeavingTheBaseByMoreThanTenBlocks_EndsItQuietly()
    {
        using var w = new IncidentTestWorld("inc_glitch_leave");
        var a = w.OnFoot("Ada");
        var core = FoundBase(w, a);
        Assert.NotNull(w.Server.StartIncidentForTest(a, "base_glitch"));
        int lines = w.Transport.Lines(a).Count(l => l.LineKey.Length > 0);

        a.State.Position = new Vector3f(core.X + WorldConstants.BaseZoneRadius + 10.5f, core.Y, core.Z + 0.5f);
        w.Server.TickIncidentsForTest();
        Assert.Single(w.Server.OpenIncidentsForTest); // ten blocks out is still close enough

        a.State.Position = new Vector3f(core.X + WorldConstants.BaseZoneRadius + 11.5f, core.Y, core.Z + 0.5f);
        w.Server.TickIncidentsForTest();

        Assert.Empty(w.Server.OpenIncidentsForTest);
        Assert.NotEqual(SvGameServer.BaseGlitchChip, w.Server.ObjectiveKeyForTest("Ada"));
        Assert.Equal(lines, w.Transport.Lines(a).Count(l => l.LineKey.Length > 0)); // nothing more was said
    }

    /// <summary>Founds the player's base in the air above their spot (a core needs no ground) and puts them beside it.</summary>
    private static Vector3i FoundBase(IncidentTestWorld w, PlayerSession owner)
    {
        var p = owner.State.Position;
        var core = new Vector3i((int)System.Math.Floor(p.X), CoreY, (int)System.Math.Floor(p.Z));
        owner.State.Position = new Vector3f(core.X - 1.5f, CoreY, core.Z + 0.5f);
        owner.State.Inventory.Add("base_core", 1, 16);
        w.Server.PlaceBlock(owner.State.PlayerId, core.X, core.Y, core.Z, "base_core");
        Assert.Single(w.Server.BaseSnapshots, b => b.OwnerId == owner.State.PlayerId);
        return core;
    }

    private static void Choose(IncidentTestWorld w, PlayerSession who, string id, string choice)
        => w.Deliver(who, new StoryPackIntent { Action = IncidentWire.ChoiceAction, PackId = id, ChapterId = choice });

    private static void Result(IncidentTestWorld w, PlayerSession who, string id, bool completed = false, bool skip = false)
        => w.Server.StoryMinigameResultForTest(who, new StoryMinigameResultIntent
        {
            Game = SvGameServer.BaseGlitchGame,
            Context = IncidentWire.MinigameContextPrefix + id,
            Completed = completed,
            Skip = skip,
        });
}
