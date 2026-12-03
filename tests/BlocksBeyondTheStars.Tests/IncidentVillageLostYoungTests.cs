// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4163 — a lost young animal: only a peaceful walking herd species loses one; it stands 40–70 blocks away with its herd
/// in reach, follows a player who comes close and waits when they walk off, cannot be hurt while it is the incident's, and
/// back with its herd the incident completes and pays once; any end leaves it an ordinary animal.
/// </summary>
public sealed class IncidentVillageLostYoungTests
{
    /// <summary>The first start planet whose roster (seed 4152) has a species that may lose a young one.</summary>
    private static readonly Lazy<string> Planet = new(() =>
    {
        foreach (string planet in new[] { "meadowlands", "varied", "savanna", "boreal", "jungle", "swamp", "tundra", "highland" })
        {
            using var probe = new IncidentTestWorld("inc_young_probe_" + planet, c => c.StartPlanet = planet);
            if (probe.Server.SpeciesRoster.Any(SvGameServer.LostYoungSpeciesFits))
            {
                return planet;
            }
        }

        throw new InvalidOperationException("no start planet with a herd species that may lose a young one");
    });

    private static IncidentTestWorld World(string name) => new(name, c => c.StartPlanet = Planet.Value);

    private static CreatureSpecies Herd() => new()
    {
        Id = "sp_t",
        Habitat = CreatureHabitat.Land,
        Temperament = CreatureTemperament.Passive,
        SocialGroupSize = 4,
        Legs = 4,
        BodyPlan = CreatureBodyPlan.Standard,
    };

    private static double Flat(Vector3f a, Vector3f b) => Math.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Z - b.Z) * (a.Z - b.Z)));

    [Fact]
    public void OnlyAPeacefulWalkingHerdSpecies_LosesAYoungOne()
    {
        Assert.True(SvGameServer.LostYoungSpeciesFits(Herd()));
        var skittish = Herd();
        skittish.Temperament = CreatureTemperament.Skittish;
        Assert.True(SvGameServer.LostYoungSpeciesFits(skittish));

        static CreatureSpecies With(Action<CreatureSpecies> change)
        {
            var sp = Herd();
            change(sp);
            return sp;
        }

        Assert.False(SvGameServer.LostYoungSpeciesFits(With(sp => sp.Temperament = CreatureTemperament.Aggressive)));
        Assert.False(SvGameServer.LostYoungSpeciesFits(With(sp => sp.Temperament = CreatureTemperament.PackHunter)));
        Assert.False(SvGameServer.LostYoungSpeciesFits(With(sp => sp.Temperament = CreatureTemperament.Territorial)));
        Assert.False(SvGameServer.LostYoungSpeciesFits(With(sp => sp.BodyPlan = CreatureBodyPlan.Colossus)), "a giant");
        Assert.False(SvGameServer.LostYoungSpeciesFits(With(sp => sp.Habitat = CreatureHabitat.Water)), "a swimmer");
        Assert.False(SvGameServer.LostYoungSpeciesFits(With(sp => sp.Habitat = CreatureHabitat.Air)), "a flyer");
        Assert.False(SvGameServer.LostYoungSpeciesFits(With(sp => sp.HasGasSac = true)), "a floating grazer");
        Assert.False(SvGameServer.LostYoungSpeciesFits(With(sp => sp.SocialGroupSize = 1)), "a loner");
        Assert.False(SvGameServer.LostYoungSpeciesFits(With(sp => { sp.DuelTame = true; sp.PackDefender = true; })), "a story animal");
        Assert.False(SvGameServer.LostYoungSpeciesFits(With(sp => sp.BodyPlan = CreatureBodyPlan.Soundeling)), "a story animal");
    }

    [Fact]
    public void TheStart_PutsAYoungOneFortyToSeventyBlocksAway_WithItsHerd_MarkedAndKept()
    {
        using var w = World("inc_young_start");
        var s = w.OnFoot("Ada");

        string id = Assert.IsType<string>(w.Server.StartIncidentForTest(s, "lost_young"));

        var young = Assert.IsType<CombatEntity>(w.Server.LostYoungForTest(id));
        Assert.Equal(SvGameServer.LostYoungSize, young.SizeScale);
        Assert.InRange(Flat(young.Position, s.State.Position), 39.0, 71.5);
        Assert.Contains(w.Server.Creatures, c => c.SpeciesId == young.SpeciesId && !c.IncidentYoung);
        Assert.Single(w.Transport.Lines(s, SvGameServer.LostYoungStartLine));
        Assert.Contains(w.Server.VisibleMarkersForTest(s.State.PlayerId), m => m.Id == "incident:" + id);
        Assert.Equal(SvGameServer.LostYoungChip, w.Server.ObjectiveKeyForTest(s.State.PlayerId));

        // Far from the player, the young one and its herd are not pruned while the incident holds them.
        for (int i = 0; i < 6; i++)
        {
            w.Server.Tick(0.5);
        }

        Assert.Same(young, w.Server.LostYoungForTest(id));
        Assert.Contains(w.Server.Creatures, c => c.SpeciesId == young.SpeciesId && !c.IncidentYoung && c.IncidentHold == id);
    }

    [Fact]
    public void ItFollowsAPlayerWhoComesClose_StopsBesideThem_AndWaitsWhenTheyWalkOff()
    {
        using var w = World("inc_young_follow");
        var s = w.OnFoot("Ada");
        string id = w.Server.StartIncidentForTest(s, "lost_young")!;
        var young = w.Server.LostYoungForTest(id)!;
        var at = young.Position;

        s.State.Position = new Vector3f(at.X + 5f, at.Y, at.Z);
        w.Server.TickIncidentsForTest();
        Assert.Equal(s.State.PlayerId, young.IncidentFollows);
        Assert.Equal(SvGameServer.LostYoungHerdChip, w.Server.ObjectiveKeyForTest(s.State.PlayerId));

        w.Server.Tick(0.1);
        Assert.Equal(MoveMode.Seek, young.Loco.Mode); // five blocks off: it walks after the player

        s.State.Position = new Vector3f(young.Position.X + 1f, young.Position.Y, young.Position.Z);
        w.Server.Tick(0.1);
        Assert.Equal(MoveMode.Pause, young.Loco.Mode); // right beside them: it stands

        s.State.Position = new Vector3f(young.Position.X + 50f, young.Position.Y, young.Position.Z);
        w.Server.TickIncidentsForTest();
        Assert.Equal(string.Empty, young.IncidentFollows);
        Assert.Equal(SvGameServer.LostYoungChip, w.Server.ObjectiveKeyForTest(s.State.PlayerId));
        w.Server.Tick(0.1);
        Assert.Equal(MoveMode.Pause, young.Loco.Mode); // nobody leads it: it waits where it is
    }

    [Fact]
    public void WhileItIsTheIncidents_ItCannotBeHurt()
    {
        using var w = World("inc_young_hurt");
        var s = w.OnFoot("Ada");
        string id = w.Server.StartIncidentForTest(s, "lost_young")!;
        var young = w.Server.LostYoungForTest(id)!;
        s.State.Position = new Vector3f(young.Position.X + 1f, young.Position.Y, young.Position.Z);

        w.Server.AttackEntity(s.State.PlayerId, young.Id);

        Assert.Equal(young.HullMax, young.Hull);
        Assert.Contains(w.Transport.To<ActionRejected>(s), r => r.Reason == SvGameServer.LostYoungNoAttack);
        Assert.Same(young, w.Server.LostYoungForTest(id));
    }

    [Fact]
    public void BackWithItsHerd_ItCompletes_PaysOnce_AndIsAnOrdinaryAnimalAgain()
    {
        using var w = World("inc_young_home");
        var s = w.OnFoot("Ada");
        var near = w.OnFoot("Bo");
        var far = w.OnFoot("Cy");
        string id = w.Server.StartIncidentForTest(s, "lost_young")!;
        var young = w.Server.LostYoungForTest(id)!;
        s.State.Position = new Vector3f(young.Position.X + 3f, young.Position.Y, young.Position.Z);
        far.State.Position = new Vector3f(young.Position.X + 300f, young.Position.Y, young.Position.Z);
        w.Server.TickIncidentsForTest();
        Assert.Equal(s.State.PlayerId, young.IncidentFollows);
        int ada = s.State.KnowledgePoints, bo = near.State.KnowledgePoints, cy = far.State.KnowledgePoints;

        var adult = w.Server.Creatures.First(c => c.SpeciesId == young.SpeciesId && !c.IncidentYoung);
        young.Position = new Vector3f(adult.Position.X + 4f, adult.Position.Y, adult.Position.Z);
        s.State.Position = new Vector3f(young.Position.X + 2f, young.Position.Y, young.Position.Z);
        near.State.Position = new Vector3f(young.Position.X - 6f, young.Position.Y, young.Position.Z);
        w.Server.TickIncidentsForTest();

        Assert.Empty(w.Server.OpenIncidentsForTest);
        Assert.Equal(ada + 3, s.State.KnowledgePoints);
        Assert.Equal(bo + 3, near.State.KnowledgePoints); // within 24 blocks of the young one
        Assert.Equal(cy, far.State.KnowledgePoints);
        Assert.Equal(1, s.State.StepProgress["incident:lost_young"]);
        Assert.Single(w.Transport.Lines(s, SvGameServer.LostYoungDoneLine));
        Assert.Contains(young, w.Server.Creatures); // it stays — with its herd
        Assert.DoesNotContain(w.Server.Creatures, c => c.IncidentHold.Length > 0 || c.IncidentYoung);

        w.Server.TickIncidentsForTest();
        Assert.Equal(ada + 3, s.State.KnowledgePoints); // once
    }

    [Fact]
    public void AnyOtherEnd_ClearsTheMarks_AndTheYoungOneStays()
    {
        using var w = World("inc_young_end");
        var s = w.OnFoot("Ada");
        string id = w.Server.StartIncidentForTest(s, "lost_young")!;
        var young = w.Server.LostYoungForTest(id)!;

        w.Server.EndIncidentForTest(id, completed: false);

        Assert.Contains(young, w.Server.Creatures);
        Assert.False(young.IncidentYoung);
        Assert.DoesNotContain(w.Server.Creatures, c => c.IncidentHold == id);
        Assert.DoesNotContain(w.Server.VisibleMarkersForTest(s.State.PlayerId), m => m.Id == "incident:" + id);
    }
}
