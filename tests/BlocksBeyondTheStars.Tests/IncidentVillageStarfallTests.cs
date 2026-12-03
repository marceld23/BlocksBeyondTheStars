// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Geometry;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4165 — a night of shooting stars: only at night near a village with three villagers who can come; the villagers gather
/// for 90 s and go back to their routine; the sky effect is on for whoever is within 120 blocks of the plaza (also a late
/// arrival) and off when they leave or it ends; half a minute near the plaza brings the present once.
/// </summary>
public sealed class IncidentVillageStarfallTests
{
    private const string Village = "Starham";
    private const double Night = 0.9, Day = 0.4;

    /// <summary>A village round the player (its plaza where they stand) with <paramref name="people"/> villagers on it.</summary>
    private static (Vector3f Plaza, List<int> People) MakeVillage(IncidentTestWorld w, PlayerSession s, int people, double dayFraction = Night)
    {
        var p = s.State.Position;
        int x = (int)Math.Floor(p.X), y = (int)Math.Floor(p.Y), z = (int)Math.Floor(p.Z);
        w.Server.RegisterTestSettlementForTest(Village, new Vector3i(x - 12, y - 1, z - 12), new Vector3i(x + 12, y + 8, z + 12));
        var ids = new List<int>();
        for (int i = 0; i < people; i++)
        {
            ids.Add(w.Server.SpawnVillagerForTest(Village, new Vector3f(x + 4.5f + i, y, z + 2.5f)));
        }

        w.Server.SetLocalDayFractionForTest(dayFraction, x);
        return (new Vector3f(x + 0.5f, y, z + 0.5f), ids);
    }

    private static List<IncidentState> Sky(IncidentTestWorld w, PlayerSession s)
        => w.Transport.To<IncidentState>(s).Where(m => m.Kind == IncidentEffects.Starfall).ToList();

    [Fact]
    public void ByDay_IsNotFeasible()
    {
        using var w = new IncidentTestWorld("inc_star_day");
        var s = w.OnFoot("Ada");
        MakeVillage(w, s, people: 4, dayFraction: Day);

        Assert.Null(w.Server.StartIncidentForTest(s, "starfall"));
    }

    [Fact]
    public void FewerThanThreeVillagers_IsNotFeasible()
    {
        using var w = new IncidentTestWorld("inc_star_few");
        var s = w.OnFoot("Ada");
        MakeVillage(w, s, people: 2);

        Assert.Null(w.Server.StartIncidentForTest(s, "starfall"));
    }

    [Fact]
    public void TheGathering_Starts_EndsAfterNinetySeconds_AndTheVillagersGoBackToTheirRoutine()
    {
        using var w = new IncidentTestWorld("inc_star_run");
        var s = w.OnFoot("Ada");
        var (_, people) = MakeVillage(w, s, people: 3);

        string id = Assert.IsType<string>(w.Server.StartIncidentForTest(s, "starfall"));

        Assert.True(w.Server.StarfallGatheringForTest(id));
        Assert.Equal(3, w.Server.StarfallAttendeesForTest(id));
        Assert.All(people, n => Assert.True(w.Server.NpcInFestivalPhaseForTest(n)));
        Assert.Equal(Village, Assert.Single(w.Transport.Lines(s, SvGameServer.StarfallStartLine)).LineArg);
        Assert.Equal(SvGameServer.StarfallChip, w.Server.ObjectiveKeyForTest(s.State.PlayerId));
        Assert.Null(w.Server.FestivalForTest(Village)); // no village festival was planned or held

        w.Server.AdvanceUptimeForTest(SvGameServer.StarfallGatheringSeconds + 1);
        w.Server.TickVillageFestivalsForTest();

        Assert.False(w.Server.StarfallGatheringForTest(id));
        Assert.All(people, n => Assert.Null(w.Server.FestivalPlaceForTest(n))); // the routine takes them back
        Assert.Single(w.Server.OpenIncidentsForTest); // the sky goes on until the incident's lifetime is over
    }

    [Fact]
    public void TheSky_IsOnWithinRange_AlsoForALateArrival_AndOffWhenTheyLeaveOrItEnds()
    {
        using var w = new IncidentTestWorld("inc_star_sky");
        var s = w.OnFoot("Ada");
        var late = w.OnFoot("Bo");
        var (plaza, _) = MakeVillage(w, s, people: 3);
        late.State.Position = new Vector3f(plaza.X + 200f, plaza.Y, plaza.Z);
        string id = w.Server.StartIncidentForTest(s, "starfall")!;

        Assert.True(Assert.Single(Sky(w, s)).Active);
        Assert.Empty(Sky(w, late));

        late.State.Position = new Vector3f(plaza.X + 100f, plaza.Y, plaza.Z);
        w.Server.TickIncidentsForTest();
        Assert.True(Assert.Single(Sky(w, late)).Active);

        late.State.Position = new Vector3f(plaza.X + 150f, plaza.Y, plaza.Z);
        w.Server.TickIncidentsForTest();
        Assert.False(Sky(w, late).Last().Active);

        w.Server.EndIncidentForTest(id, completed: false);
        Assert.False(Sky(w, s).Last().Active);
        Assert.False(w.Server.StarfallGatheringForTest(id)); // the ring is given up with the incident
    }

    [Fact]
    public void HalfAMinuteNearThePlaza_BringsThePresentOnce()
    {
        using var w = new IncidentTestWorld("inc_star_gift");
        var s = w.OnFoot("Ada");
        MakeVillage(w, s, people: 3);
        string id = w.Server.StartIncidentForTest(s, "starfall")!;
        int knowledge = s.State.KnowledgePoints, crystals = s.State.Inventory.CountOf("crystal");
        w.Server.TickIncidentsForTest();

        for (int i = 0; i < 29; i++)
        {
            w.Server.AdvanceUptimeForTest(1);
            w.Server.TickIncidentsForTest();
        }

        Assert.Equal(knowledge, s.State.KnowledgePoints);
        Assert.Empty(w.Transport.Lines(s, SvGameServer.StarfallGiftLine));

        for (int i = 0; i < 5; i++)
        {
            w.Server.AdvanceUptimeForTest(1);
            w.Server.TickIncidentsForTest();
        }

        Assert.Equal(knowledge + 1, s.State.KnowledgePoints);
        Assert.Equal(crystals + 1, s.State.Inventory.CountOf("crystal"));
        Assert.Single(w.Transport.Lines(s, SvGameServer.StarfallGiftLine));
        Assert.NotNull(w.Server.OpenIncidentsForTest.SingleOrDefault(i => i.Id == id)); // no task: it runs on
    }
}
