// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// An incident is optional content (#4152): a handler that throws must never break the tick, a button or the server's
/// stop — the fault is logged, the incident ends quietly and whatever it brought is cleaned up.
/// </summary>
public sealed class IncidentFaultGuardTests
{
    [Fact]
    public void AHandlerThatThrowsInItsTick_EndsItsIncident_AndTheServerGoesOn()
    {
        using var w = new IncidentTestWorld("FaultTick");
        var s = w.OnFoot("Ada");
        var handler = new IncidentHandler((lead, inc) =>
        {
            w.Server.IncidentNpc(inc, "settler", "settlers", lead.State.Position);
            return true;
        })
        {
            Tick = _ => throw new InvalidOperationException("boom"),
        };
        var inc = w.Server.StartTestIncidentForTest(s, IncidentProbe.Definition(), handler);
        Assert.NotNull(inc);
        Assert.Single(inc!.Npcs);

        w.Server.AdvanceUptimeForTest(2);
        w.Server.TickIncidentsForTest(); // must not throw

        Assert.True(inc.Ended);
        Assert.Empty(w.Server.OpenIncidentsForTest);
        Assert.Empty(inc.Npcs); // the generic cleanup still ran
    }

    [Fact]
    public void AHandlerThatThrowsOnAButton_EndsItsIncident_Quietly()
    {
        using var w = new IncidentTestWorld("FaultChoice");
        var s = w.OnFoot("Ada");
        var handler = new IncidentHandler((_, _) => true)
        {
            Choice = (_, _, _) => throw new InvalidOperationException("boom"),
        };
        var inc = w.Server.StartTestIncidentForTest(s, IncidentProbe.Definition(), handler);
        Assert.NotNull(inc);

        w.Deliver(s, new StoryPackIntent { Action = IncidentWire.ChoiceAction, PackId = inc!.Id, ChapterId = "yes" });

        Assert.True(inc.Ended);
        Assert.Empty(w.Server.OpenIncidentsForTest);
    }

    [Fact]
    public void AHandlerThatThrowsAtItsStart_StartsNothing_AndLeavesNothingBehind()
    {
        using var w = new IncidentTestWorld("FaultStart");
        var s = w.OnFoot("Ada");
        int npcsBefore = w.Server.NpcRosterForTest().Count;
        var handler = new IncidentHandler((lead, inc) =>
        {
            w.Server.IncidentNpc(inc, "settler", "settlers", lead.State.Position);
            throw new InvalidOperationException("boom");
        });

        Assert.Null(w.Server.StartTestIncidentForTest(s, IncidentProbe.Definition(), handler));
        Assert.Empty(w.Server.OpenIncidentsForTest);
        Assert.Equal(npcsBefore, w.Server.NpcRosterForTest().Count);
    }

    [Fact]
    public void AHandlerThatThrowsInItsEnd_StillGetsTheGenericCleanup_AndTheServerStops()
    {
        var w = new IncidentTestWorld("FaultEnd");
        var s = w.OnFoot("Ada");
        var handler = new IncidentHandler((lead, inc) =>
        {
            w.Server.IncidentNpc(inc, "settler", "settlers", lead.State.Position);
            return true;
        })
        {
            End = (_, _) => throw new InvalidOperationException("boom"),
        };
        var inc = w.Server.StartTestIncidentForTest(s, IncidentProbe.Definition(), handler);
        Assert.NotNull(inc);

        w.Dispose(); // the server ends every open incident before it saves and stops — and must not throw

        Assert.True(inc!.Ended);
        Assert.Empty(inc.Npcs);
        Assert.False(w.Server.OpenIncidentsForTest.Any());
    }
}
