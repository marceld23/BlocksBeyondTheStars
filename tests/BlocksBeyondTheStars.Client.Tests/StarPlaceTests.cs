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

    /// <summary>What a sweep over many universes saw.</summary>
    private sealed class Seen
    {
        public int Scenes, Balls, Inner;
        public float LeastBallFromAPlanet = float.MaxValue, LeastGap = float.MaxValue, LeastGapInBalls = float.MaxValue;
        public double WidestAngle;
        public List<float> LoneMoons { get; } = new();
    }

    /// <summary>The angle the ball fills from the launch point, in degrees.</summary>
    private static double Angle(StarPlace place, float x, float z)
        => 2.0 * Math.Asin(place.Ball / MathF.Sqrt((x * x) + (z * z))) * 180.0 / Math.PI;

    /// <summary>Launches from every body of a universe: the usual room, and #4757: the star fills 30 degrees at most and stands at least
    /// three quarters of its radius off the world one took off from.</summary>
    private static void Sweep(long seed, WorldDescription desc, Seen seen)
    {
        foreach (var system in new UniverseGenerator(seed, desc, TestContent.Shared).Generate().Systems)
        {
            int planets = system.Bodies.Count(b => b.Kind == CelestialKind.Planet), moons = system.Bodies.Count(b => b.Kind == CelestialKind.Moon);
            foreach (var home in Launches(system))
            {
                string where = $"seed {seed} variance {desc.SystemVariance} belts {desc.AsteroidBelts}: launched from {home.Id}";
                var at = LayOut(system, home);
                AssertRoom(at, where);
                seen.Scenes++;
                seen.Inner += home.Id.EndsWith("-p0", StringComparison.Ordinal) ? 1 : 0;
                if (planets == 1 && moons >= 4 && home.Kind == CelestialKind.Moon)
                {
                    seen.LoneMoons.Add(at.Place.Ball);
                }

                if (home.Kind == CelestialKind.Planet)
                {
                    seen.LeastBallFromAPlanet = Math.Min(seen.LeastBallFromAPlanet, at.Place.Ball);
                }

                if (!at.Place.Stands)
                {
                    continue;
                }

                seen.Balls++;
                double angle = Angle(at.Place, at.X, at.Z);
                Assert.True(angle <= 30.0, $"{where}: the star fills {angle:0} degrees");
                seen.WidestAngle = Math.Max(seen.WidestAngle, angle);
                float gap = GapToHome(at.X, at.Z, at.Scene.HomeRadius, at.Place);
                Assert.True(gap >= at.Place.Ball * 0.75f, $"{where}: {gap:0} between the world and a star of radius {at.Place.Ball:0}");
                seen.LeastGap = Math.Min(seen.LeastGap, gap);
                seen.LeastGapInBalls = Math.Min(seen.LeastGapInBalls, gap / at.Place.Ball);
            }
        }
    }

    /// <summary>From the surface of the world one took off from, drawn below the flight plane, to the ball's.</summary>
    private static float GapToHome(float x, float z, float homeRadius, StarPlace place)
    {
        float dx = x - SystemBodyLayout.HomeX, dy = SystemBodyLayout.HomeY, dz = z - SystemBodyLayout.HomeZ;
        return MathF.Sqrt((dx * dx) + (dy * dy) + (dz * dz)) - homeRadius - place.Ball;
    }

    private static void AssertSweep(Seen seen)
    {
        string all = $"{seen.Scenes} scenes, {seen.Balls} with a ball, widest {seen.WidestAngle:0.0} degrees, least ball from a planet "
            + $"{seen.LeastBallFromAPlanet:0.0}, least gap {seen.LeastGap:0} = {seen.LeastGapInBalls:0.00} radii, lone moons {seen.LoneMoons.Count}";
        Assert.True(seen.Balls > seen.Scenes * 0.995, $"a scene without a ball is a rare one: {all}");
        Assert.True(seen.LeastBallFromAPlanet >= 30f, $"from a planet the star is bigger than any ordinary planet: {all}");
        Assert.True(seen.WidestAngle > 28.0, $"from a first orbit the star is still the biggest thing in the sky: {all}");
        Assert.True(seen.LoneMoons.Count > 100 && seen.LoneMoons.Max() > 40f, $"the sample holds lone giants with 4 to 8 moons: {all}");
    }

    [Fact]
    public void FromEveryBodyOfManySystems_TheStarHasItsPlace_AndLeavesTheOthersTheirs()
    {
        var seen = new Seen();
        for (long run = 1; run <= 60; run++)
        {
            Sweep(((run - 1) % 20) + 1, new WorldDescription { SystemVariance = run > 20, AsteroidBelts = run > 40 }, seen);
        }

        Assert.True(seen.Scenes > 5000 && seen.Inner >= 700, $"expected a broad sample, got {seen.Scenes} scenes, {seen.Inner} from first planets");
        AssertSweep(seen);
    }

    /// <summary>The same over many random universes, laid out as a new world is.</summary>
    [Fact]
    [Trait("Category", "Slow")]
    public void FromEveryBodyOfAHundredNewUniverses_TheStarIsNeverTooNear()
    {
        var seen = new Seen();
        var seeds = new Random(4757);
        for (int run = 0; run < 100; run++)
        {
            Sweep(seeds.NextInt64(), new WorldDescription
            {
                SystemVariance = true,
                AsteroidBelts = true,
                TerrainGeneration = WorldDescription.CurrentTerrainGeneration,
                StarSystemCount = WorldDescription.NewWorldStarSystemCount,
            }, seen);
        }

        Assert.True(seen.Scenes > 30000, $"expected a broad sample, got {seen.Scenes} scenes");
        AssertSweep(seen);
    }

    /// <summary>The biggest world there is on the nearest orbit there is, all the way round.</summary>
    [Fact]
    public void TheBiggestWorldOnTheNearestOrbit_KeepsItsDistance()
    {
        float homeRadius = SystemBodyLayout.HomeDiameter(SystemBodyLayout.OrbitDiameter(16000)) * 0.5f;
        float orbit = (UniverseGenerator.BaseOrbit - 70f) * SystemBodyLayout.FlightViewScale;
        for (int degrees = 0; degrees < 360; degrees++)
        {
            float x = orbit * MathF.Cos(degrees * MathF.PI / 180f), z = orbit * MathF.Sin(degrees * MathF.PI / 180f);
            var place = StarPlace.Settle(x, z, default, default, default, default, homeRadius, default);
            Assert.InRange(place.Ball, 35f, (orbit * StarPlace.LaunchShare) + Tolerance);
            Assert.InRange(Angle(place, x, z), 28.0, 29.1);
            Assert.True(GapToHome(x, z, homeRadius, place) >= place.Ball * 0.75f, $"at {degrees} degrees");
        }
    }

    [Fact]
    public void InSol_TheSunIsBigAsAStarCanBe_ButSmallerFromMercury()
    {
        var def = TestContent.Shared.FixedSystems.Single(s => s.Id == "sol");
        var sol = FixedSystemBuilder.Build(def, StarSystemOrigin.Fixed, 0f, 0f, (_, fallback) => fallback);
        foreach (var home in Launches(sol))
        {
            var at = LayOut(sol, home);
            AssertRoom(at, $"Sol from {home.Id}");
            Assert.Equal(home.Id == "sol-mercury" ? 40.2f : StarPlace.MaxBall, at.Place.Ball, 0.01f);
            Assert.InRange(Angle(at.Place, at.X, at.Z), 0.0, 29.0);
            Assert.True(GapToHome(at.X, at.Z, at.Scene.HomeRadius, at.Place) >= at.Place.Ball, $"Sol from {home.Id}: too near");
        }
    }

    /// <summary>The flight camera sees this far (<c>SpaceView</c>). No world may hang farther from the one a ship took off from, with
    /// some way to fly in the other direction.</summary>
    [Fact]
    public void FromEveryWorldOfSol_TheFarthestIsWithinTheCamerasReach()
    {
        string view = File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", "SpaceView.cs"));
        const string set = "Camera.farClipPlane = ";
        string value = view[(view.IndexOf(set, StringComparison.Ordinal) + set.Length)..];
        float far = float.Parse(value[..value.IndexOf("f;", StringComparison.Ordinal)], System.Globalization.CultureInfo.InvariantCulture);
        var def = TestContent.Shared.FixedSystems.Single(s => s.Id == "sol");
        var sol = FixedSystemBuilder.Build(def, StarSystemOrigin.Fixed, 0f, 0f, (_, fallback) => fallback);
        foreach (var home in Launches(sol))
        {
            var scene = LayOut(sol, home).Scene;
            for (int i = 0; i < scene.R.Length; i++)
            {
                float away = MathF.Sqrt((scene.X[i] * scene.X[i]) + (scene.Z[i] * scene.Z[i])) + scene.R[i];
                Assert.True(away + 100f <= far, $"{scene.Ids[i]} hangs {away:0} from {home.Id}, the camera sees {far}");
            }
        }
    }

    [Fact]
    public void AMoonRightBesideItsStar_SeesThePictureInTheSky()
    {
        float beside = (StarPlace.MinBall / StarPlace.LaunchShare) - 1f;
        Assert.False(StarPlace.Settle(beside, 0f, default, default, default, default, 60f, default).Stands);
        Assert.Equal(StarPlace.MinBall, StarPlace.Settle(beside + 1f, 0f, default, default, default, default, 60f, default).Ball, 0.01f);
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
        float[] x = { 300f, 240f }, z = { 0f, 0f }, r = { 27f, 11f };
        var place = StarPlace.Settle(200f, 0f, x, z, r, new[] { true, false }, 60f, Array.Empty<int>());
        Assert.True(place.Ball >= 30f, $"the star shrank to {place.Ball}");
        float dx = x[1] - 200f;
        Assert.True(MathF.Sqrt((dx * dx) + (z[1] * z[1])) >= 11f + SystemBodyLayout.KeepOutMargin + place.Limit - Tolerance);
        Assert.InRange(x[0], 295f, 315f); // the planet all but keeps its place: the server sends landing traders there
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
