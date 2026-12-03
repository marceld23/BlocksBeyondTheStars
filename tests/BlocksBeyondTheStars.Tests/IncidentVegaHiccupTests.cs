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
/// #4166 — VEGA has the hiccups: a line with two cures for the lead player and the hiccup sound; either answer gets her
/// reply, pays the knowledge once and ends it; no answer ends it quietly with its lifetime.
/// </summary>
public sealed class IncidentVegaHiccupTests
{
    [Fact]
    public void TheStart_SaysTheLine_WithTwoCures_AndPlaysTheHiccup()
    {
        using var w = new IncidentTestWorld("inc_hiccup_start");
        var s = w.OnFoot("Ada");

        string id = w.Server.StartIncidentForTest(s, "vega_hiccup")!;

        var line = Assert.Single(w.Transport.Lines(s, SvGameServer.VegaHiccupStartLine));
        Assert.Equal((byte)3, line.Kind);
        var buttons = line.Choices.Select(c =>
        {
            Assert.True(ShipAiChoices.TryDecode(c, out string label, out string action, out string pack, out string choice));
            return (label, action, pack, choice);
        }).ToList();
        Assert.Equal(
            new[]
            {
                (SvGameServer.VegaHiccupBooLabel, IncidentWire.ChoiceAction, id, "boo"),
                (SvGameServer.VegaHiccupBreathLabel, IncidentWire.ChoiceAction, id, "breath"),
            },
            buttons);
        Assert.Contains(w.Transport.To<SoundFx>(s), fx => fx.SoundId == SvGameServer.VegaHiccupSound);
    }

    [Fact]
    public void AClientWithoutButtons_HearsThePlainLine()
    {
        using var w = new IncidentTestWorld("inc_hiccup_plain");
        var s = w.OnFoot("Ada", choices: false);

        Assert.NotNull(w.Server.StartIncidentForTest(s, "vega_hiccup"));

        Assert.Empty(Assert.Single(w.Transport.Lines(s, SvGameServer.VegaHiccupStartLine)).Choices);
    }

    [Theory]
    [InlineData("boo", SvGameServer.VegaHiccupBooReply)]
    [InlineData("breath", SvGameServer.VegaHiccupBreathReply)]
    public void EitherAnswer_Replies_PaysOnce_AndEndsIt(string choice, string reply)
    {
        using var w = new IncidentTestWorld("inc_hiccup_" + choice);
        var s = w.OnFoot("Ada");
        int knowledge = s.State.KnowledgePoints;
        string id = w.Server.StartIncidentForTest(s, "vega_hiccup")!;

        w.Deliver(s, new StoryPackIntent { Action = IncidentWire.ChoiceAction, PackId = id, ChapterId = choice });

        Assert.Single(w.Transport.Lines(s, reply));
        Assert.Equal(knowledge + 1, s.State.KnowledgePoints);
        Assert.Equal(1, s.State.StepProgress["incident:vega_hiccup"]);
        Assert.Empty(w.Server.OpenIncidentsForTest);

        w.Deliver(s, new StoryPackIntent { Action = IncidentWire.ChoiceAction, PackId = id, ChapterId = choice });
        Assert.Equal(knowledge + 1, s.State.KnowledgePoints); // a late second click pays nothing
        Assert.Single(w.Transport.Lines(s, reply));
    }

    [Fact]
    public void AnUnknownAnswer_ChangesNothing()
    {
        using var w = new IncidentTestWorld("inc_hiccup_unknown");
        var s = w.OnFoot("Ada");
        int knowledge = s.State.KnowledgePoints;
        string id = w.Server.StartIncidentForTest(s, "vega_hiccup")!;

        w.Deliver(s, new StoryPackIntent { Action = IncidentWire.ChoiceAction, PackId = id, ChapterId = "sneeze" });

        Assert.Equal(knowledge, s.State.KnowledgePoints);
        Assert.Single(w.Server.OpenIncidentsForTest);
    }

    [Fact]
    public void NoAnswer_EndsItQuietly_WithItsLifetime()
    {
        using var w = new IncidentTestWorld("inc_hiccup_expire");
        var s = w.OnFoot("Ada");
        int knowledge = s.State.KnowledgePoints;
        int linesBefore = w.Transport.Lines(s).Count(l => l.LineKey.Length > 0);
        Assert.NotNull(w.Server.StartIncidentForTest(s, "vega_hiccup"));

        w.Server.AdvanceUptimeForTest(179);
        w.Server.TickIncidentsForTest();
        Assert.Single(w.Server.OpenIncidentsForTest);

        w.Server.AdvanceUptimeForTest(2);
        w.Server.TickIncidentsForTest();

        Assert.Empty(w.Server.OpenIncidentsForTest);
        Assert.Equal(knowledge, s.State.KnowledgePoints);
        Assert.Equal(linesBefore + 1, w.Transport.Lines(s).Count(l => l.LineKey.Length > 0)); // only the start line was spoken
    }

    [Fact]
    public void AnAnswerFromAPlayerElsewhere_IsIgnored()
    {
        using var w = new IncidentTestWorld("inc_hiccup_elsewhere");
        var s = w.OnFoot("Ada");
        var other = w.OnFoot("Bo");
        string id = w.Server.StartIncidentForTest(s, "vega_hiccup")!;
        w.Fly(other);

        w.Deliver(other, new StoryPackIntent { Action = IncidentWire.ChoiceAction, PackId = id, ChapterId = "boo" });

        Assert.Single(w.Server.OpenIncidentsForTest);
    }
}
