// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The school club animals (#4122, epic #4128 — Jafar's Fünfbeinpferd, Ben's Glitzerpferd, Hai-Schwein, Kuh-Alien and Verrücktes
/// Huhn): fixed species that join a fitting world of terrain generation 50 by chance, at the roster's tail (no other species
/// moves), each with its own colours on every world; never on a world with a designed roster; their pens from generation 50 only;
/// and the crazy gait.
/// </summary>
public sealed class SchoolClubAnimalsTests
{
    private static readonly GameContent Content = ContentLoader.LoadFromDirectory(TestPaths.DataDir());
    private const int Gen = WorldDescription.SchoolClubAnimalsGeneration;

    private static readonly string[] Keys = { "fuenfbeinpferd", "glitzerpferd", "hai_schwein", "kuh_alien", "verruecktes_huhn" };

    private static AuthoredCreature Record(string key) => Content.AuthoredCreatures[key];

    private static List<PlanetType> Habitable()
        => Content.Planets.Values.Where(p => StrayAnimals.WorldTakesStrays(p) && !StrayAnimals.HasDesignedRoster(p)).ToList();

    [Fact]
    public void TheFiveRecords_AreFixedSpecies_OfGeneration50_WithWorldLooks()
    {
        Assert.Equal(50, Gen);
        Assert.True(WorldDescription.CurrentTerrainGeneration >= Gen); // every later generation has them too (51: the city services)
        foreach (string key in Keys)
        {
            var r = Record(key);
            Assert.Equal(Gen, r.MinGeneration);
            Assert.True(r.FixedName, key);
            Assert.True(r.WorldLooks, key);
            Assert.InRange(r.WildElsewhere, 0.1, 0.6);
            Assert.Contains(r, Content.StrayAnimalRecords);
        }

        Assert.Equal(CreatureBodyPlan.Horse, Record("fuenfbeinpferd").BodyPlan);
        Assert.Equal(5, Record("fuenfbeinpferd").Legs);
        Assert.Equal(CreatureTemperament.Passive, Record("fuenfbeinpferd").Temperament);
        Assert.Equal(new[] { "temperate" }, Record("fuenfbeinpferd").FloraThemes); // only the green worlds
        Assert.NotEqual("creature_meat", Record("fuenfbeinpferd").DropItem);

        var glitter = Record("glitzerpferd");
        Assert.Equal(CreatureBodyPlan.Horse, glitter.BodyPlan);
        Assert.True(glitter.Sparkles && glitter.Glows && glitter.GiftsWhenCalm);
        Assert.Equal("crystal", glitter.GiftItem);
        Assert.True(glitter.WildElsewhere < Record("fuenfbeinpferd").WildElsewhere, "the glittering horse is the rare one");

        var pig = Record("hai_schwein");
        Assert.Equal(CreatureSnoutStyle.Pig, pig.SnoutStyle);
        Assert.Equal(2, pig.DorsalFins);
        Assert.Equal(CreatureHabitat.Amphibian, pig.Habitat);
        Assert.Equal(CreatureTemperament.Territorial, pig.Temperament);
        Assert.True(pig.GuardRange > 0f && pig.BiteDamage > 0f && pig.BiteInterval > 0f, "it bites");
        Assert.True(pig.BiteDamage < HoundRules.BiteDamage, "a snap, gentler than the Schuppenhund's bite");

        Assert.Equal(2, Record("kuh_alien").Antennae);
        Assert.Equal("milk", Record("kuh_alien").Pen);
        Assert.Equal(LocomotionStyle.Crazy, Record("verruecktes_huhn").LocoStyle);
        Assert.Equal("egg", Record("verruecktes_huhn").Pen);
    }

    [Fact]
    public void NoWorldBeforeGeneration50_HostsOne_AndAGeneration50World_AppendsThemLast()
    {
        var mine = Keys.Select(k => "au_" + k).ToHashSet();
        var strays = Content.StrayAnimalRecords;
        int seen = 0;
        foreach (var planet in Habitable())
        {
            for (long seed = 1; seed <= 12; seed++)
            {
                var old = CreatureGenerator.GenerateRoster(planet, seed, Gen - 1, Content.AuthoredCreaturesFor(planet), strays);
                Assert.DoesNotContain(old, sp => mine.Contains(sp.Id));

                // Generation 50 changes nothing but the tail: the older roster is its prefix, species for species.
                var now = CreatureGenerator.GenerateRoster(planet, seed, Gen, Content.AuthoredCreaturesFor(planet), strays);
                Assert.Equal(old.Select(s => (s.Id, s.VoiceSeed, s.ColorRgb, s.FavouriteFood)),
                    now.Take(old.Count).Select(s => (s.Id, s.VoiceSeed, s.ColorRgb, s.FavouriteFood)));
                Assert.All(now.Skip(old.Count), sp => Assert.Contains(sp.Id, mine));
                seen += now.Count - old.Count;
            }
        }

        Assert.True(seen > 50, $"only {seen} school club animals over every habitable world");
    }

    [Fact]
    public void EachLivesOnAboutItsShareOfTheWorldsItFindsGroundOn()
    {
        foreach (string key in Keys)
        {
            var r = Record(key);
            int trials = 0, hosted = 0;
            foreach (var planet in Habitable().Where(p => StrayAnimals.FindsGround(r, p)))
            {
                for (long seed = 1; seed <= 400; seed++)
                {
                    trials++;
                    if (StrayAnimals.Hosts(r, planet, WorldGenerator.RosterSeedFor(seed, "sys1-p1"), Gen))
                    {
                        hosted++;
                    }
                }
            }

            Assert.True(trials >= 400, $"{key} finds ground on no habitable type");
            Assert.InRange((double)hosted / trials, r.WildElsewhere * 0.8, r.WildElsewhere * 1.2);
        }
    }

    [Fact]
    public void AWorldWithADesignedRoster_NeitherHostsNorPensThem()
    {
        var earth = Content.GetPlanet("sol_earth")!;
        Assert.True(StrayAnimals.HasDesignedRoster(earth));
        var mine = Keys.Select(k => "au_" + k).ToHashSet();
        for (long seed = 1; seed <= 60; seed++)
        {
            var roster = CreatureGenerator.GenerateRoster(earth, seed, Gen, Content.AuthoredCreaturesFor(earth), Content.StrayAnimalRecords);
            Assert.DoesNotContain(roster, sp => mine.Contains(sp.Id));
            var kept = KeptAnimals.For(earth, seed, Gen, roster, Content.KeptAnimalRecords);
            Assert.DoesNotContain(kept.PenAnimals, sp => mine.Contains(sp.Id));
            Assert.Contains(kept.PenAnimals, sp => sp.Id == "au_cow"); // Earth's own pens stay
        }
    }

    [Fact]
    public void ThePensKeepTheAlienCowAndTheCrazyChicken_FromGeneration50Only()
    {
        var meadow = Content.GetPlanet("meadowlands")!;
        var roster = CreatureGenerator.GenerateRoster(meadow, 7, Gen, Content.AuthoredCreaturesFor(meadow), Content.StrayAnimalRecords);
        var now = KeptAnimals.For(meadow, 7, Gen, roster, Content.KeptAnimalRecords);
        Assert.Equal("milk", now.PenProductOf("au_kuh_alien"));
        Assert.Equal("egg", now.PenProductOf("au_verruecktes_huhn"));

        var old = KeptAnimals.For(meadow, 7, Gen - 1, roster, Content.KeptAnimalRecords);
        Assert.Null(old.PenProductOf("au_kuh_alien"));
        Assert.Null(old.PenProductOf("au_verruecktes_huhn"));
        Assert.Equal("milk", old.PenProductOf("au_cow")); // a generation-49 world keeps exactly its pens
    }

    [Fact]
    public void EveryWorld_DressesThemInItsOwnColours_TheFormStays()
    {
        var meadow = Content.GetPlanet("meadowlands")!;
        foreach (string key in Keys)
        {
            var r = Record(key);
            var colours = new HashSet<int>();
            for (long seed = 1; seed <= 12; seed++)
            {
                var a = CreatureGenerator.MakeAuthored(r, meadow, seed);
                var again = CreatureGenerator.MakeAuthored(r, meadow, seed);
                Assert.Equal(a.ColorRgb, again.ColorRgb); // the same world, the same animal
                Assert.Equal(a.BellyRgb, again.BellyRgb);
                Assert.Equal(r.Coats.Count, a.Coats.Count);
                for (int i = 0; i < a.Coats.Count; i++)
                {
                    Assert.Equal(r.Coats[i].Pattern, a.Coats[i].Pattern); // the form is the record's …
                    Assert.Equal(r.Coats[i].Hide, a.Coats[i].Hide);
                    Assert.Equal(a.ColorRgb, a.Coats[i].BodyRgb);         // … the colours the world's
                }

                colours.Add(a.ColorRgb);
            }

            Assert.True(colours.Count >= 6, $"{key}: only {colours.Count} body colours over twelve worlds");
            Assert.All(Record(key).Coats, c => Assert.Equal(0xFFFFFF, c.BodyRgb)); // the shared record is never painted
        }
    }

    [Fact]
    public void TheSpecies_CarriesTheNewTraits_AndAFixedName()
    {
        var meadow = Content.GetPlanet("meadowlands")!;
        var horse = CreatureGenerator.MakeAuthored(Record("fuenfbeinpferd"), meadow, 3);
        Assert.Equal("Fünfbeinpferd", horse.Name);
        Assert.Equal(5, horse.Legs);
        Assert.Equal(CreatureBodyPlan.Horse, horse.BodyPlan);

        var glitter = CreatureGenerator.MakeAuthored(Record("glitzerpferd"), meadow, 3);
        Assert.True(glitter.Sparkles);
        Assert.Equal("crystal", glitter.GiftItem);

        var pig = CreatureGenerator.MakeAuthored(Record("hai_schwein"), meadow, 3);
        Assert.Equal(CreatureSnoutStyle.Pig, pig.SnoutStyle);
        Assert.Equal(2, pig.DorsalFins);
        Assert.True(CreatureReach.BitesInChunks(pig));
        Assert.Equal(Record("hai_schwein").GuardRange, pig.GuardRange);

        Assert.Equal(2, CreatureGenerator.MakeAuthored(Record("kuh_alien"), meadow, 3).Antennae);
        Assert.Equal("Verrücktes Huhn", CreatureGenerator.MakeAuthored(Record("verruecktes_huhn"), meadow, 3).Name);

        var clone = pig.Clone();
        Assert.Equal(pig.SnoutStyle, clone.SnoutStyle); // a companion snapshot keeps them
        Assert.Equal(pig.DorsalFins, clone.DorsalFins);
    }

    [Fact]
    public void TheCrazyGait_RunsEveryKindOfMove_AndTurnsCircles()
    {
        var kinds = new HashSet<LocomotionController.CrazyMove>();
        for (uint seq = 1; seq < 64; seq++)
        {
            kinds.Add(LocomotionController.CrazyMoveOf(1234u, seq));
        }

        Assert.Equal(4, kinds.Count);

        var sp = new CreatureSpecies { Id = "au_verruecktes_huhn", LocoStyle = LocomotionStyle.Crazy, Speed = 3f, Size = 0.5f };
        var profile = LocomotionController.ForSpecies(sp);
        var strider = LocomotionController.ForSpecies(new CreatureSpecies { Id = "au_verruecktes_huhn", Speed = 3f, Size = 0.5f });
        Assert.True(profile.TurnRate > strider.TurnRate * 2f, "it turns on the spot");
        Assert.True(profile.HoldMax < strider.HoldMin, "it changes its mind all the time");

        // A circle segment keeps turning one way: the heading sweeps more than a half-turn over two seconds.
        uint seed = Enumerable.Range(1, 500).Select(i => (uint)i)
            .First(s => LocomotionController.CrazyMoveOf(s, 3) == LocomotionController.CrazyMove.CircleLeft);
        var state = new LocomotionState
        {
            Initialized = true,
            Seq = 3,
            Mode = MoveMode.Roam,
            ModeTimer = 5f,
            Heading = 0f,
            Speed = profile.CruiseSpeed,
        };
        var pos = new Vector3f(0, 0, 0);
        float swept = 0f, last = 0f;
        for (int i = 0; i < 20; i++)
        {
            var res = LocomotionController.Step(state, profile, pos, MoveMode.Roam, null, 0.1, seed);
            float d = res.Facing - last;
            while (d > Math.PI) d -= (float)(2 * Math.PI);
            while (d < -Math.PI) d += (float)(2 * Math.PI);
            swept += d;
            last = res.Facing;
            state = res.State;
            pos = res.Position;
        }

        Assert.True(swept > Math.PI, $"a circle segment swept only {swept:0.00} rad");
    }
}
