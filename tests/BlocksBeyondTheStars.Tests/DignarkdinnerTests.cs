// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The Dignarkdinner (#4275, terrain generation 53 — a blue crystal being designed by Ben from the school club), as rules: its
/// record, its body plan appended last with its own profile row and size rules, the worlds it strays onto (its share, never a
/// designed roster, never a peaceful world — and no older roster moves), its speed below a walking player's and its diamonds.
/// The server half is <see cref="DignarkdinnerServerTests"/>.
/// </summary>
public sealed class DignarkdinnerTests
{
    private static readonly Lazy<GameContent> Shipped = new(() => ContentLoader.LoadFromDirectory(TestPaths.DataDir()));

    private const int Gen = WorldDescription.HivesAndGemsGeneration;

    /// <summary>The player's walking speed in blocks per second (the footstep reference walk) — the Dignarkdinner must stay below it,
    /// so a child who walks away always escapes.</summary>
    private const float PlayerWalkSpeed = 6f;

    private static AuthoredCreature Record => Shipped.Value.AuthoredCreatures["dignarkdinner"];

    private static List<PlanetType> Habitable()
        => Shipped.Value.Planets.Values.Where(p => StrayAnimals.WorldTakesStrays(p) && !StrayAnimals.HasDesignedRoster(p)).ToList();

    [Fact]
    public void TheRecord_IsAFixedHostileStray_OfGeneration53()
    {
        Assert.Equal(53, Gen);
        Assert.True(WorldDescription.CurrentTerrainGeneration >= Gen);
        var r = Record;
        Assert.Equal(Gen, r.MinGeneration);
        Assert.True(r.FixedName);
        Assert.Equal("Dignarkdinner", r.NamePrefix);
        Assert.False(r.WorldLooks); // its own blue on every world
        Assert.InRange(r.WildElsewhere, 0.25, 0.35);
        Assert.Contains(r, Shipped.Value.StrayAnimalRecords);
        Assert.Equal(CreatureBodyPlan.CrystalBiped, r.BodyPlan);
        Assert.Equal(CreatureTemperament.Aggressive, r.Temperament);
        Assert.Equal(CreatureHabitat.Land, r.Habitat);
        Assert.Equal(2, r.Legs);
        Assert.Equal(2, r.Arms);
        Assert.InRange(r.SocialGroupSize, 1, CrystalBipedRules.MaxWildAtOnce); // alone or a pair
        Assert.True(r.BiomeExclusive);
        Assert.Equal(new[] { "crystal", "alpine", "tundra", "desert" }, r.FloraThemes);
        Assert.InRange(r.MaxHealth ?? 0f, 50f, 70f);
        Assert.InRange(r.AttackDamage ?? 0f, 4f, 6f);
        Assert.Equal(("diamond", 2, CreatureDropKind.Material), (r.DropItem, r.DropCount, r.DropKind));
        Assert.NotNull(Shipped.Value.GetItem("diamond"));
    }

    [Fact]
    public void ThePlan_IsAppendedLast_WithItsOwnRow()
    {
        Assert.Equal((int)CreatureBodyPlan.Horse + 1, (int)CreatureBodyPlan.CrystalBiped); // persisted numbers never move
        Assert.Equal(22, (int)CreatureBodyPlan.CrystalBiped);
        Assert.Equal(CreatureBodyPlan.CrystalBiped, Enum.GetValues(typeof(CreatureBodyPlan)).Cast<CreatureBodyPlan>().Max());

        var row = CreatureBodyPlans.Of(CreatureBodyPlan.CrystalBiped);
        Assert.Equal(CreatureBodyPlan.CrystalBiped, row.Plan);
        Assert.Same(row, CreatureBodyPlans.Of("CrystalBiped")); // the wire's name finds it
        Assert.Equal(BodyFootprint.Crystal, row.Footprint);
        Assert.Equal(BodyHeadReach.None, row.HeadReach);
        Assert.False(row.Solid);
        Assert.False(row.LongLeash);
        Assert.False(row.Giant);
        Assert.False(row.BellySlab);
        Assert.False(row.BoxTorso || row.BoxHead || row.SockLegs);

        // An older client that does not know the name draws the standard body (the unknown row's fallback).
        Assert.Same(CreatureBodyPlans.Unknown, CreatureBodyPlans.Of("SomeFuturePlan"));
    }

    [Fact]
    public void TheRules_GiveItsHeight_ItsFootprint_AndNoHeadReach()
    {
        Assert.Equal(1f, CrystalBipedRules.LegShare + CrystalBipedRules.BodyShare + CrystalBipedRules.CrownShare, 3);
        Assert.Equal(CrystalBipedRules.MinDrawnSize, CrystalBipedRules.DrawnSize(0.1f));
        Assert.Equal(CrystalBipedRules.MaxDrawnSize, CrystalBipedRules.DrawnSize(9f));
        Assert.Equal(1.7f, CrystalBipedRules.HeightFor(1.7f), 3);
        Assert.Equal(2, CrystalBipedRules.BodyHeightCells(1.7f, 2, 8)); // 1.7 blocks tall: two cells
        Assert.Equal(3, CrystalBipedRules.BodyHeightCells(3f, 2, 8));
        Assert.Equal(2, CrystalBipedRules.BodyHeightCells(0.6f, 2, 8)); // never below the minimum

        var sp = CreatureGenerator.MakeAuthored(Record, Shipped.Value.GetPlanet("tundra")!, 7);
        float radius = CreatureFootprint.Radius(sp, 1f);
        Assert.Equal(CrystalBipedRules.FootprintRadius(sp.Size), radius, 3);
        Assert.InRange(radius, 0.6f, 1.0f); // the shoulder plates: wider than the body, narrower than a block and a half
        Assert.Equal(0f, CreatureFootprint.HeadReach(sp, 1f));
    }

    [Fact]
    public void TheSpecies_CarriesItsName_ArmsColoursVoices_AndDiamonds_OnEveryWorld()
    {
        foreach (string key in new[] { "tundra", "highland", "bone_desert" })
        {
            var sp = CreatureGenerator.MakeAuthored(Record, Shipped.Value.GetPlanet(key)!, 11);
            Assert.Equal("au_dignarkdinner", sp.Id);
            Assert.Equal("Dignarkdinner", sp.Name);
            Assert.Equal(CreatureBodyPlan.CrystalBiped, sp.BodyPlan);
            Assert.Equal(2, sp.Arms);
            Assert.True(sp.Hostile);
            Assert.True(sp.Glows);
            Assert.Equal(Record.ColorRgb, sp.ColorRgb);
            Assert.Equal(Record.BellyRgb, sp.BellyRgb);
            Assert.Equal(Record.EyeRgb, sp.EyeRgb);
            Assert.NotNull(sp.Voices);
            Assert.Equal(new[] { "animal_crystal_call" }, sp.Voices!.Calm);
            Assert.Equal(new[] { "animal_crystal_alarm" }, sp.Voices.Alarm);
            Assert.Equal(("diamond", 2, CreatureDropKind.Material), (sp.DropItem, sp.DropCount, sp.DropKind));
        }

        Assert.Contains("animal_crystal_call", AnimalCalls.All);
        Assert.Contains("animal_crystal_alarm", AnimalCalls.All);
    }

    [Fact]
    public void ItIsSlowerThanAWalkingPlayer_EvenWhenItCharges()
    {
        var sp = CreatureGenerator.MakeAuthored(Record, Shipped.Value.GetPlanet("tundra")!, 3);
        var profile = LocomotionController.ForSpecies(sp);
        Assert.True(profile.CruiseSpeed < PlayerWalkSpeed, $"cruise {profile.CruiseSpeed:0.0}");
        Assert.True(profile.BurstSpeed < PlayerWalkSpeed * 0.8f, $"its charge {profile.BurstSpeed:0.0} must leave a walking child room");
        Assert.True(profile.BurstSpeed > 0f);
    }

    [Fact]
    public void NoWorldBeforeGeneration53_HostsIt_AndNoOlderRosterMoves()
    {
        var content = Shipped.Value;
        var strays = content.StrayAnimalRecords;
        int seen = 0;
        foreach (var planet in Habitable())
        {
            for (long seed = 1; seed <= 12; seed++)
            {
                var old = CreatureGenerator.GenerateRoster(planet, seed, Gen - 1, content.AuthoredCreaturesFor(planet), strays);
                Assert.DoesNotContain(old, sp => sp.Id == "au_dignarkdinner");

                // Generation 53 changes nothing but the tail: the older roster is its prefix, species for species.
                var now = CreatureGenerator.GenerateRoster(planet, seed, Gen, content.AuthoredCreaturesFor(planet), strays);
                Assert.Equal(old.Select(s => (s.Id, s.VoiceSeed, s.ColorRgb, s.FavouriteFood)),
                    now.Take(old.Count).Select(s => (s.Id, s.VoiceSeed, s.ColorRgb, s.FavouriteFood)));
                seen += now.Skip(old.Count).Count(s => s.Id == "au_dignarkdinner");
            }
        }

        Assert.True(seen > 10, $"only {seen} Dignarkdinner over every habitable world");
    }

    [Fact]
    public void ItLivesOnAboutItsShareOfTheWorldsItFindsGroundOn()
    {
        var r = Record;
        var types = Habitable().Where(p => !p.PeacefulFauna && StrayAnimals.FindsGround(r, p)).ToList();
        Assert.True(types.Count >= 5, "it finds ground on only " + string.Join(", ", types.Select(p => p.Key)));
        Assert.Contains(types, p => p.Key == "tundra");

        int trials = 0, hosted = 0;
        foreach (var planet in types)
        {
            for (long seed = 1; seed <= 400; seed++)
            {
                trials++;
                hosted += StrayAnimals.Hosts(r, planet, WorldGenerator.RosterSeedFor(seed, "sys1-p1"), Gen) ? 1 : 0;
            }
        }

        Assert.InRange((double)hosted / trials, r.WildElsewhere * 0.8, r.WildElsewhere * 1.2);
    }

    [Fact]
    public void ItNeverLivesOnADesignedRoster_NorOnAPeacefulWorld()
    {
        var content = Shipped.Value;
        var r = Record;
        var earth = content.GetPlanet("sol_earth")!;
        Assert.True(StrayAnimals.HasDesignedRoster(earth));

        var sounders = content.GetPlanet("sounder_world")!;
        var valuma = content.GetPlanet("valuma")!;
        Assert.True(sounders.PeacefulFauna && valuma.PeacefulFauna);
        Assert.True(StrayAnimals.WorldTakesStrays(sounders));
        Assert.True(StrayAnimals.FindsGround(r, sounders)); // its crystal zone: only the peaceful gate keeps it away

        int wouldRoll = 0;
        for (long seed = 1; seed <= 200; seed++)
        {
            long rosterSeed = WorldGenerator.RosterSeedFor(seed, "sys1-p1");
            foreach (var planet in new[] { earth, sounders, valuma })
            {
                Assert.False(StrayAnimals.Hosts(r, planet, rosterSeed, Gen), $"{planet.Key} seed {seed}");
                var roster = CreatureGenerator.GenerateRoster(planet, rosterSeed, Gen, content.AuthoredCreaturesFor(planet), content.StrayAnimalRecords);
                Assert.DoesNotContain(roster, sp => sp.Id == "au_dignarkdinner");
            }

            wouldRoll += StrayAnimals.Roll(r, sounders, rosterSeed) < r.WildElsewhere ? 1 : 0;
        }

        Assert.True(wouldRoll > 20, "the roll alone would have put it on the Soaniri world");
    }

    [Fact]
    public void ThePeacefulGate_StopsOnlyHunters_AndNoOlderStrayIsOne()
    {
        var sounders = Shipped.Value.GetPlanet("sounder_world")!;
        var tundra = Shipped.Value.GetPlanet("tundra")!;
        Assert.True(StrayAnimals.HuntsOnAPeacefulWorld(new AuthoredCreature { Temperament = CreatureTemperament.Aggressive }, sounders));
        Assert.True(StrayAnimals.HuntsOnAPeacefulWorld(new AuthoredCreature { Temperament = CreatureTemperament.PackHunter }, sounders));
        Assert.False(StrayAnimals.HuntsOnAPeacefulWorld(new AuthoredCreature { Temperament = CreatureTemperament.Passive }, sounders));
        Assert.False(StrayAnimals.HuntsOnAPeacefulWorld(new AuthoredCreature { Temperament = CreatureTemperament.Territorial }, sounders));
        Assert.False(tundra.PeacefulFauna);
        Assert.False(StrayAnimals.HuntsOnAPeacefulWorld(Record, tundra));

        // Every stray before generation 53 is no hunter, so the new gate moves no older world's roster.
        var older = Shipped.Value.StrayAnimalRecords.Where(x => x.MinGeneration < Gen).ToList();
        Assert.NotEmpty(older);
        Assert.All(older, x => Assert.False(x.Temperament is CreatureTemperament.Aggressive or CreatureTemperament.PackHunter, x.Key));
    }
}
