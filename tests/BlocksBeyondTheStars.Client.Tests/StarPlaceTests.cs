// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using Scene = BlocksBeyondTheStars.Client.Tests.SystemBodyLayoutTests.Scene;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4725: the star of the flight view is a ball with a limit. It has to leave the launch column free from every body of every system
/// (the old bug #3919 was a climb that ended in a planet's shell), nothing may cut into it, and where there is no room it is the
/// picture in the sky it was before.
/// </summary>
public sealed class StarPlaceTests
{
    private const float Tolerance = 0.01f;

    /// <summary>The scene as SpaceView.PlaceSystemBodies lays it out, with the star in it.</summary>
    private static (Scene Scene, StarPlace Place, float X, float Z) LayOut(StarSystem system, CelestialBody home, float otherRoom = float.MaxValue)
    {
        var scene = SystemBodyLayoutTests.Plan(system, home);
        float x = -home.SystemX * SystemBodyLayout.FlightViewScale, z = -home.SystemZ * SystemBodyLayout.FlightViewScale;
        var plain = SystemBodyLayoutTests.LayOut(system, home);
        var place = StarPlace.Settle(x, z, scene.X, scene.Z, scene.R, scene.Planets, scene.HomeRadius, scene.HomeMoons, otherRoom);
        for (int i = 0; i < scene.R.Length; i++)
        {
            float dx = scene.X[i] - plain.X[i], dz = scene.Z[i] - plain.Z[i];
            Assert.True(!scene.Planets[i] || (dx * dx) + (dz * dz) < 226f, $"{home.Id}: the planet {scene.Ids[i]} gave way to the star");
        }

        return (scene, place, x, z);
    }

    private static IEnumerable<CelestialBody> Launches(StarSystem system)
        => system.Bodies.Where(b => b.Kind is CelestialKind.Planet or CelestialKind.Moon or CelestialKind.AsteroidField);

    /// <summary>Launch column free, no body's shell in the limit, no body in the ball, and the usual gaps between the bodies.</summary>
    private static void AssertRoom((Scene Scene, StarPlace Place, float X, float Z) at, string where)
    {
        var (s, place, x, z) = at;
        SystemBodyLayoutTests.AssertColumnClear(s, where);
        SystemBodyLayoutTests.AssertClearGaps(s, where);
        if (!place.Stands)
        {
            Assert.Equal(0f, place.Limit);
            return;
        }

        Assert.InRange(place.Ball, StarPlace.MinBall, StarPlace.MaxBall);
        Assert.Equal(place.Ball + StarPlace.LimitMargin, place.Limit);
        float column = MathF.Sqrt((x * x) + (z * z));
        Assert.True(column >= place.Limit + SystemBodyLayout.LaunchColumnClearance - Tolerance, $"{where}: the star's limit reaches the launch column");
        for (int i = 0; i < s.R.Length; i++)
        {
            float dx = s.X[i] - x, dy = s.Y[i], dz = s.Z[i] - z;
            float gap = MathF.Sqrt((dx * dx) + (dy * dy) + (dz * dz)) - s.R[i] - SystemBodyLayout.KeepOutMargin - place.Limit;
            Assert.True(gap >= -Tolerance, $"{where}: the shell of {s.Ids[i]} reaches {-gap:0.0} into the star's limit");
        }
    }

    [Fact]
    public void FromEveryBodyOfManySystems_TheStarHasItsPlace_AndLeavesTheOthersTheirs()
    {
        int scenes = 0, balls = 0, moonsBesideTheStar = 0;
        var loneMoons = new List<float>();
        for (long run = 1; run <= 60; run++)
        {
            long seed = ((run - 1) % 20) + 1;
            var desc = new WorldDescription { SystemVariance = run > 20, AsteroidBelts = run > 40 };
            foreach (var system in new UniverseGenerator(seed, desc, TestContent.Shared).Generate().Systems)
            {
                int planets = system.Bodies.Count(b => b.Kind == CelestialKind.Planet), moons = system.Bodies.Count(b => b.Kind == CelestialKind.Moon);
                foreach (var home in Launches(system))
                {
                    var at = LayOut(system, home);
                    AssertRoom(at, $"seed {seed} run {run}: launched from {home.Id}");
                    scenes++;
                    balls += at.Place.Stands ? 1 : 0;
                    moonsBesideTheStar += at.Place.Stands ? 0 : 1;
                    if (planets == 1 && moons >= 4 && home.Kind == CelestialKind.Moon)
                    {
                        loneMoons.Add(at.Place.Ball);
                    }

                    if (home.Kind == CelestialKind.Planet)
                    {
                        Assert.True(at.Place.Ball >= 19.5f, $"seed {seed}: from the planet {home.Id} the star is only {at.Place.Ball:0.0} big");
                    }
                }
            }
        }

        Assert.True(scenes > 5000, $"expected a broad sample, got {scenes} scenes");
        Assert.True(balls > scenes * 0.97, $"only {balls} of {scenes} scenes have a ball");
        Assert.True(moonsBesideTheStar > 0, "the sample should hold a moon right beside its star");
        Assert.True(loneMoons.Count > 100 && loneMoons.Contains(0f) && loneMoons.Max() > 40f, "lone giants with 4 to 8 moons: from no ball to a big one");
    }

    [Fact]
    public void InSol_TheSunStandsInFullSize_FromMercuryToPluto()
    {
        var def = TestContent.Shared.FixedSystems.Single(s => s.Id == "sol");
        var sol = FixedSystemBuilder.Build(def, StarSystemOrigin.Fixed, 0f, 0f, (_, fallback) => fallback);
        foreach (var home in Launches(sol))
        {
            var at = LayOut(sol, home);
            AssertRoom(at, $"Sol from {home.Id}");
            Assert.Equal(StarPlace.MaxBall, at.Place.Ball);
        }
    }

    [Fact]
    public void TheFinale_WhichIsWhereTheStarIs_HasNoBallAndNoLimit()
    {
        var core = new CelestialBody { Id = "guardian-core", Kind = CelestialKind.Planet, PlanetType = "barren" };
        var system = new StarSystem { Id = "guardian-finale" };
        system.Bodies.Add(core);
        Assert.False(LayOut(system, core).Place.Stands);
    }

    [Fact]
    public void WithoutRoomForABall_TheSceneIsLaidOutAsBefore()
    {
        // A moon between the launch column and a star 40 units away: the star gives up, and the moon stays where it was.
        float[] x = { 30f, 300f }, z = { 0f, 0f }, plainX = { 30f, 300f }, plainZ = { 0f, 0f }, r = { 8f, 25f };
        Assert.False(StarPlace.Settle(27f, 0f, x, z, r, new[] { false, true }, 60f, Array.Empty<int>()).Stands);
        SystemBodyLayout.SeparateXZ(plainX, plainZ, r, SystemBodyLayout.HomeX, SystemBodyLayout.HomeZ, 60f, Array.Empty<int>());
        Assert.Equal(plainX, x);
        Assert.Equal(plainZ, z);
    }

    [Fact]
    public void AMoonExactlyBetweenItsPlanetAndTheStar_ComesOutBesideTheLine()
    {
        float[] x = { 200f, 140f }, z = { 0f, 0f }, r = { 27f, 11f };
        var place = StarPlace.Settle(100f, 0f, x, z, r, new[] { true, false }, 60f, Array.Empty<int>());
        Assert.True(place.Ball >= 30f, $"the star shrank to {place.Ball}");
        float dx = x[1] - 100f;
        Assert.True(MathF.Sqrt((dx * dx) + (z[1] * z[1])) >= 11f + SystemBodyLayout.KeepOutMargin + place.Limit - Tolerance);
        Assert.InRange(x[0], 195f, 215f); // the planet all but keeps its place: the server sends landing traders there
    }

    /// <summary>A generated station's lowest block is 44 units over the plane; the star under it must not reach a hull or its docking
    /// ships. One a player built may hang anywhere, and so may the story's derelict in the plane.</summary>
    [Fact]
    public void UnderAStation_TheStarStaysLow()
    {
        Assert.InRange(StarPlace.Within(StarPlace.RoomBesideStation(0f, 60f, 0f, 90f, false)).Limit, 30f, 40f);
        Assert.InRange(StarPlace.Within(StarPlace.RoomBesideStation(70f, 60f, 60f, 140f, false)).Limit, 30f, 45f);
        Assert.Equal(StarPlace.MaxBall, StarPlace.Within(StarPlace.RoomBesideStation(160f, 60f, 100f, 90f, false)).Ball);
        Assert.False(StarPlace.Within(StarPlace.RoomBesideStation(12f, 3f, 5f, 300f, false)).Stands);
        Assert.False(StarPlace.Within(StarPlace.RoomBesideStation(12f, 3f, 5f, 300f, true)).Stands);
        Assert.InRange(StarPlace.Within(StarPlace.RoomBesideStation(0f, 70f, 0f, 200f, true)).Limit, 30f, 50f);
    }

    /// <summary>Derelicts and giant wrecks hang behind the launch point, the cruiser's wreck where it fell. Wherever the star stands, its
    /// limit touches no hull: the server's own places and sizes (GIANT_SHIPS.md § 8; a derelict as broad as it is long).</summary>
    [Theory]
    [InlineData(28.5f, 36f, 118f, 0f, 0f)]    // carrier
    [InlineData(31.5f, 35.5f, 125f, 0f, 0f)]  // battleship, the longest
    [InlineData(51.5f, 23f, 123f, 0f, 0f)]    // squid, the widest
    [InlineData(51.5f, 23f, 123f, 0f, -300f)] // pushed on behind other hulls
    [InlineData(20f, 12f, 20f, -95f, 0f)]     // derelict stations
    [InlineData(45f, 20f, 45f, 95f, 0f)]
    [InlineData(45f, 20f, 45f, 0f, -140f)]
    public void AWreckBehindTheLaunchPoint_IsClearOfTheStar(float halfX, float halfY, float halfZ, float x, float further)
        => AssertClearOfHull(halfX, halfY, halfZ, x, 50f + halfY, -110f - halfZ + further);

    [Theory]
    [InlineData(0f)]
    [InlineData(70f)]
    [InlineData(-90f)]
    [InlineData(-260f)]
    public void TheCruisersWreck_IsClearOfTheStar(float z) => AssertClearOfHull(15.5f, 12.5f, 44f, 60f, 56.5f, z);

    private static void AssertClearOfHull(float halfX, float halfY, float halfZ, float x, float y, float z)
    {
        int full = 0;
        for (float starX = -400f; starX <= 400f; starX += 10f)
        {
            for (float starZ = -700f; starZ <= 300f; starZ += 10f)
            {
                var place = StarPlace.Within(StarPlace.RoomBesideStation(x - starX, y, z - starZ, z, false));
                float dx = Math.Max(0f, MathF.Abs(x - starX) - halfX), dy = y - halfY, dz = Math.Max(0f, MathF.Abs(z - starZ) - halfZ);
                float gap = MathF.Sqrt((dx * dx) + (dy * dy) + (dz * dz)) - place.Limit;
                Assert.True(place.Stands && gap >= 2f, $"star at {starX}, {starZ}: ball {place.Ball}, {gap:0.0} from the hull");
                full += place.Ball >= StarPlace.MaxBall ? 1 : 0;
            }
        }

        Assert.True(full > 4000, $"a star well beside the wreck keeps its size, got {full} of 8181 places");
    }

    [Fact]
    public void TheSmallestRoom_IsTheSmallestBall()
    {
        Assert.False(StarPlace.Within(StarPlace.MinBall + StarPlace.LimitMargin - 0.1f).Stands);
        Assert.Equal(StarPlace.MinBall, StarPlace.Within(StarPlace.MinBall + StarPlace.LimitMargin).Ball);
        Assert.Equal(StarPlace.MaxBall, StarPlace.Within(float.MaxValue).Ball);
        Assert.False(StarPlace.Within(-5f).Stands);
    }
}
