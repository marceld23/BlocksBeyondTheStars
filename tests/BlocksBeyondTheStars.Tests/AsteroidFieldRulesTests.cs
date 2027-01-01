// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>#4922 — what an asteroid field is made of and where it lies, without a server.</summary>
public sealed class AsteroidFieldRulesTests
{
    private static readonly uint[] Seeds = { 1, 2, 77, 4711, 3_000_000_019 };

    [Fact]
    public void AField_HasNinetyRocks_AndExactlySixtyTitaniumOre()
    {
        foreach (uint seed in Seeds)
        {
            var rocks = AsteroidFieldRules.Rocks(seed, AsteroidFieldRules.RocksFor(Frequency.Normal));
            Assert.Equal(90, rocks.Count);
            Assert.Equal(60, rocks.Sum(r => r.Titanium));
            Assert.Equal(60, rocks.Sum(r => RockShape.Build(r).Count(b => b.Value == AsteroidRocks.TitaniumOre)));
            Assert.All(rocks, r => Assert.InRange(r.Radius, 2, 7));
            Assert.All(rocks.Where(r => r.Titanium > 0), r => Assert.Equal(AsteroidRocks.Metallic, r.Family));
            Assert.InRange(rocks.Count(r => r.Family == AsteroidRocks.Icy), 1, 5); // ice has next to no use
            Assert.True(rocks.Count(r => r.Radius >= 6) >= 10, "a field needs its big rocks");
            Assert.All(rocks.Take(AsteroidFieldRules.NearRocks), r => Assert.True(r.Radius <= AsteroidRocks.BigRadius));
        }
    }

    [Fact]
    public void AnotherNumberOfRocks_LeavesTheFirstOnesAsTheyAre()
    {
        var all = AsteroidFieldRules.Rocks(5, AsteroidFieldRules.MaxRocks);
        Assert.Equal(120, all.Count);
        Assert.Equal(80, all.Sum(r => r.Titanium));
        foreach (var f in new[] { Frequency.VeryRare, Frequency.Rare, Frequency.Normal })
        {
            int n = AsteroidFieldRules.RocksFor(f);
            Assert.Equal(all.Take(n), AsteroidFieldRules.Rocks(5, n));
        }

        Assert.Equal(0, AsteroidFieldRules.RocksFor(Frequency.Off));
        Assert.Empty(AsteroidFieldRules.Rocks(5, 0));
        Assert.NotEqual(all, AsteroidFieldRules.Rocks(7, AsteroidFieldRules.MaxRocks));
    }

    [Fact]
    public void ARock_IsOneUnevenBody_WithPlainStoneAndItsLootInside()
    {
        foreach (int radius in new[] { 2, 3, 5, 7, 10 })
        {
            var shapes = new HashSet<int>();
            for (uint seed = 1; seed <= 12; seed++)
            {
                var rock = new RockRecipe(seed * 7919, radius, AsteroidRocks.Stony, 0);
                var blocks = RockShape.Build(rock);
                Assert.Equal(blocks, RockShape.Build(rock));
                Assert.True(RockRecipe.TryParse(rock.ToString(), out var again) && again == rock);
                shapes.Add(blocks.Count);

                int ball = Enumerable.Range(-radius, (2 * radius) + 1).Sum(x => Enumerable.Range(-radius, (2 * radius) + 1)
                    .Sum(y => Enumerable.Range(-radius, (2 * radius) + 1).Count(z => (x * x) + (y * y) + (z * z) <= radius * radius)));
                Assert.InRange(blocks.Count, ball * 0.35, ball * 1.02);
                Assert.Equal(Math.Min(blocks.Count, AsteroidRocks.Loot(AsteroidRocks.Stony, radius)[0].Count), blocks.Count(b => b.Value == "iron_ore"));
                Assert.Equal(blocks.Count, Connected(blocks.Select(b => b.Key).ToHashSet()));
            }

            Assert.True(shapes.Count >= (radius == 2 ? 3 : 8), $"only {shapes.Count} different rocks of radius {radius}");
        }
    }

    /// <summary>A big rock pays four times while it is shot: most quarters hold ore (694 of 840 here). One without pays with the next one.</summary>
    [Fact]
    public void MostQuartersOfABigRock_HoldOre()
    {
        int quarters = 0, withOre = 0;
        foreach (var rock in Seeds.SelectMany(s => AsteroidFieldRules.Rocks(s, 90)).Where(r => r.Radius > AsteroidRocks.BigRadius))
        {
            var blocks = RockShape.Build(rock).ToDictionary(b => b.Key, b => b.Value);
            var cells = blocks.Keys.ToDictionary(k => k, _ => new BlockId(1));
            int quarter = blocks.Count / 4;
            for (int q = 0; q < 4; q++)
            {
                Assert.True(RockAim.TryHit(cells, new Vector3f(0.5f, 0.5f, 0.5f), new Vector3f(40f, 10f, 5f), default, out var hit, out _));
                var gone = RockAim.Crater(cells, hit, q == 3 ? cells.Count : quarter);
                quarters++;
                withOre += gone.Exists(c => blocks[c] != RockShape.StoneBlock) ? 1 : 0;
                gone.ForEach(c => cells.Remove(c));
            }
        }

        Assert.True(withOre >= quarters * 0.8, $"{withOre} of {quarters} quarters hold ore");
    }

    private static int Connected(HashSet<Vector3i> cells)
    {
        var todo = new Queue<Vector3i>();
        var seen = new HashSet<Vector3i> { cells.First() };
        todo.Enqueue(seen.First());
        while (todo.Count > 0)
        {
            var c = todo.Dequeue();
            foreach (var n in new[]
            {
                new Vector3i(c.X + 1, c.Y, c.Z), new Vector3i(c.X - 1, c.Y, c.Z), new Vector3i(c.X, c.Y + 1, c.Z),
                new Vector3i(c.X, c.Y - 1, c.Z), new Vector3i(c.X, c.Y, c.Z + 1), new Vector3i(c.X, c.Y, c.Z - 1),
            })
            {
                if (cells.Contains(n) && seen.Add(n))
                {
                    todo.Enqueue(n);
                }
            }
        }

        return seen.Count;
    }

    [Fact]
    public void TheBlocksThatAreGone_ReadBackAsTheyWere()
    {
        var whole = RockShape.Build(new RockRecipe(99, 6, AsteroidRocks.Metallic, 5));
        var gone = whole.Where((_, i) => i % 3 == 0 || i % 7 == 2).Select(b => b.Key).ToHashSet();
        string packed = RockShape.PackGone(whole, c => !gone.Contains(c));
        Assert.True(gone.SetEquals(RockShape.UnpackGone(whole, packed)));
        Assert.True(packed.Length < 260, $"{packed.Length} characters for a rock of {whole.Count} blocks");
        Assert.Equal(string.Empty, RockShape.PackGone(whole, _ => true));
        Assert.Empty(RockShape.UnpackGone(whole, "AAAA")); // of another rock
        Assert.Empty(RockShape.UnpackGone(whole, "not base 64!"));
    }

    // ---------------------------------------------------------------- the place

    private static float Drawn(CelestialBody b) => b.Kind == CelestialKind.Planet ? 60f : 24f;

    private static StarSystem System(params CelestialBody[] bodies)
    {
        var system = new StarSystem { Id = "sys9", Name = "Nine" };
        system.Bodies.AddRange(bodies);
        return system;
    }

    private static CelestialBody Body(string id, CelestialKind kind, float flightX, float flightZ, string? planetType = null)
        => new() { Id = id.Contains(':', StringComparison.Ordinal) ? id : "sys9-" + id, Kind = kind, SystemId = "sys9", SystemX = flightX / SystemBodyLayout.FlightViewScale, SystemZ = flightZ / SystemBodyLayout.FlightViewScale, PlanetType = planetType };

    [Fact]
    public void TheField_LiesAroundTheAsteroidWithTheMostRoom_AndKeepsClearOfEverything()
    {
        var system = System(
            Body("p", CelestialKind.Planet, 900, 0), Body("a1", CelestialKind.AsteroidField, 1000, 60),
            Body("st1", CelestialKind.SpaceStation, 1060, 180), Body("st2", CelestialKind.SpaceStation, 1000, -90),
            Body("a2", CelestialKind.AsteroidField, -1500, 300), Body("st", CelestialKind.SpaceStation, -1420, 380),
            Body("w", CelestialKind.Wreck, -1560, 180), Body("pstation:Ada:1", CelestialKind.SpaceStation, -1450, 300)); // built later: no part of this
        var site = AsteroidFieldPlanner.Site(system, Drawn)!;
        Assert.Equal("sys9-a2", site.BodyId);
        Assert.Equal("sys9-a2", site.Key);
        Assert.Equal(-1500f, site.X, 1);

        foreach (uint seed in Seeds)
        {
            var rocks = AsteroidFieldRules.Rocks(seed, 90);
            var places = AsteroidFieldPlanner.Places(site, rocks, seed);
            Assert.Equal(places, AsteroidFieldPlanner.Places(site, rocks, seed));
            var there = Enumerable.Range(0, 90).Where(i => places[i] is not null).Select(i => (At: places[i]!.Value, R: rocks[i].Radius)).ToList();
            Assert.True(there.Count >= 80, $"only {there.Count} rocks found room");
            foreach (var (at, r) in there)
            {
                Assert.True(Math.Abs(at.X - site.X) <= site.HalfX && Math.Abs(at.Y) <= AsteroidFieldPlanner.HalfHeight && Math.Abs(at.Z - site.Z) <= site.HalfZ);
                Assert.True(Flat(at, -1420, 380) >= 65 + r - 0.2, "a rock in front of the station");
                Assert.True(Flat(at, -1560, 180) >= 50 + r - 0.2, "a rock in the wreck");
                Assert.True(Flat(at, -1500, 300) >= 26 + r - 0.2, "a rock in the asteroid");
                Assert.DoesNotContain(there, o => o.At.DistanceSquared(at) > 0.01f
                    && Math.Sqrt(o.At.DistanceSquared(at)) - o.R - r < AsteroidFieldPlanner.Gap);
            }

            Assert.Contains(there, t => Flat(t.At, -1500, 300) <= 60); // at hand for whoever arrives there
        }
    }

    private static double Flat(Vector3f at, double x, double z) => Math.Sqrt(((at.X - x) * (at.X - x)) + ((at.Z - z) * (at.Z - z)));

    [Fact]
    public void ASystemWithoutAnAsteroid_HasItsFieldBesideAPlanet_AndTheSchoolClubsAsteroidIsNeverIt()
    {
        var system = System(Body("p", CelestialKind.Planet, 900, 0), Body("kuba", CelestialKind.AsteroidField, -900, 0, "asteroid_kuba_w"));
        var site = AsteroidFieldPlanner.Site(system, Drawn)!;
        Assert.Equal(string.Empty, site.BodyId);
        Assert.Equal("sys:sys9", site.Key);
        Assert.InRange(Math.Sqrt(((site.X - 900) * (site.X - 900)) + (site.Z * site.Z)), 240, 260);
        Assert.Null(AsteroidFieldPlanner.Site(System(), Drawn));
    }

    [Fact]
    public void InRolledGalaxies_NearlyEveryFieldHasRoomForItsRocks()
    {
        int fields = 0, full = 0;
        for (long seed = 1; seed <= 6; seed++)
        {
            var universe = new UniverseGenerator(seed, new WorldDescription { AsteroidBelts = true, SystemVariance = true }, TestContent.Shared).Generate();
            foreach (var system in universe.Systems)
            {
                if (AsteroidFieldPlanner.Site(system, Drawn) is not { } site)
                {
                    continue;
                }

                fields++;
                var rocks = AsteroidFieldRules.Rocks((uint)seed * 31, 90);
                full += AsteroidFieldPlanner.Places(site, rocks, (uint)seed * 31).Count(p => p is not null) >= 75 ? 1 : 0;
            }
        }

        Assert.True(fields > 30);
        Assert.True(full >= fields * 0.9, $"{full} of {fields} fields hold at least 75 of their 90 rocks");
    }
}
