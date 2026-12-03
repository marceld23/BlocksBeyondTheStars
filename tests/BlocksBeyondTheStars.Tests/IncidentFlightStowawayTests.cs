// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4158 — the stowaway: a launch from a world with a peaceful walking species remembers one; VEGA finds the young animal
/// within five minutes of it; landing back home lets one small animal of that species out next to the ship (clear ground,
/// outside every hull) and pays once; landing elsewhere pays nothing; any other way out leaves nothing behind.
/// </summary>
public sealed class IncidentFlightStowawayTests
{
    /// <summary>A planet type whose worlds host peaceful walking animals.</summary>
    private const string AnimalPlanet = "meadowlands";

    private static IncidentTestWorld AnimalWorld(string name) => new(name, c => c.StartPlanet = AnimalPlanet);

    private static CreatureSpecies Species(CreatureTemperament temper = CreatureTemperament.Passive, CreatureHabitat habitat = CreatureHabitat.Land,
        bool wings = false, float giant = 0f, bool angered = false)
        => new() { Id = "sp_t", Name = "Testling", Temperament = temper, Habitat = habitat, HasWings = wings, GiantHeight = giant, AngeredByMining = angered };

    [Fact]
    public void OnlyPeacefulWalkers_ThatAreNoGiants_MayStowAway()
    {
        Assert.True(SvGameServer.StowawayEligible(Species()));
        Assert.True(SvGameServer.StowawayEligible(Species(CreatureTemperament.Skittish)));
        Assert.False(SvGameServer.StowawayEligible(Species(CreatureTemperament.Territorial)));
        Assert.False(SvGameServer.StowawayEligible(Species(CreatureTemperament.Aggressive)));
        Assert.False(SvGameServer.StowawayEligible(Species(CreatureTemperament.PackHunter)));
        Assert.False(SvGameServer.StowawayEligible(Species(habitat: CreatureHabitat.Water)));
        Assert.False(SvGameServer.StowawayEligible(Species(habitat: CreatureHabitat.Air)));
        Assert.False(SvGameServer.StowawayEligible(Species(habitat: CreatureHabitat.Amphibian)));
        Assert.False(SvGameServer.StowawayEligible(Species(habitat: CreatureHabitat.Cave)));
        Assert.False(SvGameServer.StowawayEligible(Species(wings: true)));
        Assert.False(SvGameServer.StowawayEligible(Species(giant: 12f)));
        Assert.False(SvGameServer.StowawayEligible(Species(angered: true)));
    }

    [Fact]
    public void ALaunch_RemembersAnEligibleSpeciesOfTheLaunchWorld()
    {
        using var w = AnimalWorld("inc_stow_launch");
        var s = w.OnFoot("Ada");
        var roster = w.Server.SpeciesRoster.ToList();
        Assert.Contains(roster, SvGameServer.StowawayEligible);

        w.Fly(s);

        var remembered = w.Server.StowawayLaunchSpeciesForTest(s);
        Assert.NotNull(remembered);
        Assert.Contains(remembered!, roster);
        Assert.True(SvGameServer.StowawayEligible(remembered!));
    }

    [Fact]
    public void ALaunch_FromAWorldWithoutAnEligibleSpecies_RemembersNothing_AndNothingStarts()
    {
        using var w = AnimalWorld("inc_stow_none");
        var s = w.OnFoot("Ada");
        w.Server.SetSpeciesRosterForTest(new[] { Species(CreatureTemperament.Aggressive), Species(habitat: CreatureHabitat.Water) });

        w.Fly(s);

        Assert.Null(w.Server.StowawayLaunchSpeciesForTest(s));
        Assert.Null(w.Server.StartIncidentForTest(s, SvGameServer.StowawayKey));
        Assert.Empty(w.Transport.Lines(s, SvGameServer.StowawayStartLine));
    }

    [Fact]
    public void TheFind_ComesOnlyWithinFiveMinutesOfTheLaunch_AndNamesSpeciesAndWorld()
    {
        using var w = AnimalWorld("inc_stow_window");
        var s = w.OnFoot("Ada");
        string body = s.CurrentLocationId;
        w.Fly(s);
        Assert.NotNull(w.Server.StowawayLaunchSpeciesForTest(s));

        w.Server.AdvanceUptimeForTest(SvGameServer.StowawayLaunchWindow + 1);
        Assert.Null(w.Server.StartIncidentForTest(s, SvGameServer.StowawayKey));

        w.Server.LeaveSpace(s.State.PlayerId);
        s.State.AboardShip = true;
        w.Fly(s); // a fresh launch
        Assert.NotNull(w.Server.StartIncidentForTest(s, SvGameServer.StowawayKey));

        var line = Assert.Single(w.Transport.Lines(s, SvGameServer.StowawayStartLine));
        string[] args = line.LineArg.Split('\u001F');
        Assert.Equal(2, args.Length);
        Assert.Equal(w.Server.Galaxy.FindBody(body)!.Name, args[1]);
        Assert.False(string.IsNullOrEmpty(args[0]));
        Assert.Equal(SvGameServer.StowawayChip, w.Server.OpenIncidentsForTest.Single().ChipKey);
        Assert.Null(w.Server.StowawayLaunchSpeciesForTest(s)); // the launch is used up
    }

    [Fact]
    public void LandingHome_LetsOneSmallAnimalOut_OnClearGround_AndPaysOnce()
    {
        using var w = new IncidentTestWorld("inc_stow_home", c =>
        {
            c.StartPlanet = AnimalPlanet;
            c.PlaceStarterShip = true; // the ship stands on the pad again after the landing — the animal must be outside it
        });
        var s = w.OnFoot("Ada");
        string body = s.CurrentLocationId;
        w.Fly(s);
        var species = w.Server.StowawayLaunchSpeciesForTest(s)!;
        Assert.NotNull(w.Server.StartIncidentForTest(s, SvGameServer.StowawayKey));
        int knowledge = s.State.KnowledgePoints;
        int smallBefore = Young(w, species).Length;

        w.Deliver(s, new LeaveSpaceIntent { PadIndex = -1 });

        Assert.Equal(body, s.CurrentLocationId);
        Assert.False(w.Server.InSpace(s.State.PlayerId));
        var young = Young(w, species);
        Assert.Equal(smallBefore + 1, young.Length);
        var animal = young.Last();
        var feet = new Vector3i((int)System.Math.Floor(animal.Position.X), (int)System.Math.Floor(animal.Position.Y), (int)System.Math.Floor(animal.Position.Z));
        Assert.False(Solid(w, feet), "the animal stands in a wall");
        Assert.False(Solid(w, new Vector3i(feet.X, feet.Y + 1, feet.Z)), "the animal's head is in a wall");
        Assert.Contains(s.State.PlayerId, w.Server.PlacedHullOwnersForTest());
        Assert.False(w.Server.ShipInteriorContainsCellForTest(feet.X, feet.Y, feet.Z), "the animal is inside the ship");
        Assert.False(w.Server.ShipInteriorContainsCellForTest(feet.X, feet.Y + 1, feet.Z), "the animal is inside the ship");
        Assert.Equal(knowledge + IncidentTestWorld.Content.FindIncident(SvGameServer.StowawayKey)!.Knowledge, s.State.KnowledgePoints);
        Assert.Equal(1, s.State.StepProgress["incident:stowaway"]);
        Assert.Single(w.Transport.Lines(s, SvGameServer.StowawayHomeLine));
        Assert.Empty(w.Server.OpenIncidentsForTest);
    }

    [Fact]
    public void LandingElsewhere_ItRunsOff_NoAnimal_NoReward()
    {
        using var w = AnimalWorld("inc_stow_elsewhere");
        var s = w.OnFoot("Ada");
        string home = s.CurrentLocationId;
        var galaxy = w.Server.Galaxy;
        var other = galaxy.AllBodies().First(b => b.SystemId == galaxy.FindBody(home)!.SystemId && b.Id != home
            && b.Kind is Shared.World.CelestialKind.Planet or Shared.World.CelestialKind.Moon
            && !string.IsNullOrEmpty(b.PlanetType) && IncidentTestWorld.Content.GetPlanet(b.PlanetType!) is not null);
        w.Fly(s);
        Assert.NotNull(w.Server.StartIncidentForTest(s, SvGameServer.StowawayKey));
        w.Server.Travel(s.State.PlayerId, other.Id);

        Assert.Equal(other.Id, s.CurrentLocationId);
        Assert.DoesNotContain(w.Server.Creatures, c => c.SizeScale == SvGameServer.StowawaySizeScale);
        Assert.False(s.State.StepProgress.ContainsKey("incident:stowaway")); // not paid (the first landing on a new world pays its own knowledge)
        Assert.Single(w.Transport.Lines(s, SvGameServer.StowawayElsewhereLine));
        Assert.Empty(w.Transport.Lines(s, SvGameServer.StowawayHomeLine));
        Assert.Empty(w.Server.OpenIncidentsForTest);
    }

    [Fact]
    public void LeavingTheFlightWithoutALanding_OrTheLifetimeRunningOut_LeavesNothingBehind()
    {
        using var w = AnimalWorld("inc_stow_quiet");
        var s = w.OnFoot("Ada");
        var other = w.OnFoot("Bo");
        w.Fly(s);
        w.Fly(other);
        var species = w.Server.StowawayLaunchSpeciesForTest(s)!;
        Assert.NotNull(w.Server.StartIncidentForTest(s, SvGameServer.StowawayKey));
        int knowledge = s.State.KnowledgePoints;
        int young = Young(w, species).Length;

        w.Server.LeaveSpace(s.State.PlayerId); // gone without a landing (as a station boarding or the ship's interior does)
        w.Server.TickIncidentsForTest();

        Assert.Empty(w.Server.OpenIncidentsForTest);
        Assert.Equal(knowledge, s.State.KnowledgePoints);
        Assert.Equal(young, Young(w, species).Length);
        Assert.Empty(w.Transport.Lines(s, SvGameServer.StowawayHomeLine));
        Assert.Empty(w.Transport.Lines(s, SvGameServer.StowawayElsewhereLine));

        // The lifetime: the second pilot's stowaway (their own launch) runs out quietly.
        Assert.NotNull(w.Server.StartIncidentForTest(other, SvGameServer.StowawayKey));
        w.Server.AdvanceUptimeForTest(IncidentTestWorld.Content.FindIncident(SvGameServer.StowawayKey)!.LifetimeSeconds + 1);
        w.Server.TickIncidentsForTest();
        Assert.DoesNotContain(w.Server.OpenIncidentsForTest, i => i.Key == SvGameServer.StowawayKey); // (the schedule may roll a new one)
        Assert.Empty(w.Transport.Lines(other, SvGameServer.StowawayHomeLine));
    }

    private static CombatEntity[] Young(IncidentTestWorld w, CreatureSpecies species)
        => w.Server.Creatures.Where(c => c.SpeciesId == species.Id && c.SizeScale == SvGameServer.StowawaySizeScale).ToArray();

    private static bool Solid(IncidentTestWorld w, Vector3i cell)
    {
        var id = w.Server.World.GetBlock(cell);
        return !id.IsAir && IncidentTestWorld.Content.BlockById(id) is { Solid: true };
    }
}
