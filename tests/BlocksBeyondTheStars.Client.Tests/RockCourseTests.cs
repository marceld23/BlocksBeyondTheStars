// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using BlocksBeyondTheStars.Client.Core;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using Xunit.Abstractions;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4922 — what the flight view does with every rock of a field in every frame: the autopilot's way round the next one, and
/// the weapon's distance, which costs nothing for a rock out of range.</summary>
[Trait("Suite", "ClientCore")]
public sealed class RockCourseTests
{
    private const float TopSpeed = 14f * 1.9f; // the fastest ship
    private const float Half = 6f; // half the diagonal of a middle-sized rock's box

    private readonly ITestOutputHelper _output;

    public RockCourseTests(ITestOutputHelper output) => _output = output;

    private static Vector3 Point(Vector3 from, Vector3 target, params Vector3[] rocks)
    {
        var course = new RockCourse(from, target);
        foreach (var rock in rocks)
        {
            course.Look(rock, Half);
        }

        return course.Point;
    }

    [Fact]
    public void OnlyARockOnTheCourse_AndNear_ChangesIt()
    {
        var target = new Vector3(0f, 0f, 300f);
        Assert.Equal(target, Point(default, target));
        Assert.Equal(target, Point(default, target, new Vector3(0f, 0f, -20f)));  // behind
        Assert.Equal(target, Point(default, target, new Vector3(15f, 0f, 40f)));  // beside
        Assert.Equal(target, Point(default, target, new Vector3(0f, 0f, 120f)));  // far ahead
        Assert.Equal(target, Point(default, target, new Vector3(0f, 0f, 330f)));  // behind the target
        Assert.Equal(default, Point(default, default, new Vector3(0f, 0f, 5f)));  // no way to go

        var rock = new Vector3(2f, 0f, 40f);
        var round = Point(default, target, rock);
        Assert.True(round.X < -5f, $"past the side that is nearer, not at {round}");
        Assert.Equal(round, Point(default, target, new Vector3(-1f, 0f, 62f), rock)); // the next one counts, whatever the order
        Assert.Equal(round, Point(default, target, rock, new Vector3(-1f, 0f, 62f)));
    }

    /// <summary>One rock at a time from many sides: in the way, right at the start, in front of the target, and a target in the rock
    /// itself. The ship arrives, does not touch the rock and does not circle.</summary>
    [Theory]
    [InlineData(-150f, 0f, 0f, 150f, 0f, 0f)]
    [InlineData(-150f, 10f, 0f, 150f, -8f, 5f)]
    [InlineData(-45f, 0f, 0f, 150f, 0f, 0f)]
    [InlineData(-13f, 0f, 0f, 150f, 0f, 0f)]
    [InlineData(-150f, 0f, 0f, 15f, 0f, 0f)]
    [InlineData(-150f, 0f, 0f, 5f, 0f, 14f)]
    [InlineData(-150f, 0f, 0f, 24f, 0f, 0f)]
    [InlineData(-150f, 0f, 0f, 9f, 0f, 2f)]
    [InlineData(-150f, 0f, 0f, 0f, 0f, 0f)]
    [InlineData(0f, 150f, 0f, 0f, -150f, 0f)]
    [InlineData(-20f, 0f, 0f, 9f, 0f, 0f)]
    public void TheAutopilot_GoesRoundARock_AndArrives(float fx, float fy, float fz, float tx, float ty, float tz)
    {
        var rocks = new[] { new Body(default, BoxOf(3)) };
        foreach (float top in new[] { 9f, 14f, TopSpeed })
        {
            var flown = Fly(rocks, new Vector3(fx, fy, fz), new Vector3(tx, ty, tz), 10f, top, steer: true);
            Assert.True(flown.Arrived, $"never arrived at {top}");
            Assert.False(flown.Touched && fx < -40f, $"touched the rock at {top}"); // switched on right in front of it, no ship turns in time
            Assert.True(flown.Way < flown.Straight + 45f, $"{flown.Way:0} flown for {flown.Straight:0}");
        }
    }

    /// <summary>Real fields crossed from every side, to the far side and to points inside them.</summary>
    [Fact]
    public void TheAutopilot_CrossesARealField_WithoutTouchingARock()
    {
        int flights = 0, touched = 0, straight = 0;
        float worst = 0f;
        for (uint seed = 1; seed <= 4; seed++)
        {
            var rocks = Field(seed * 977);
            var random = new Random((int)seed);
            for (int i = 0; i < 60; i++)
            {
                double angle = random.NextDouble() * Math.PI * 2;
                var from = new Vector3((float)Math.Cos(angle) * 320f, ((float)random.NextDouble() * 60f) - 30f, (float)Math.Sin(angle) * 320f);
                var target = i % 3 == 0
                    ? new Vector3(((float)random.NextDouble() * 200f) - 100f, ((float)random.NextDouble() * 60f) - 30f, ((float)random.NextDouble() * 360f) - 180f)
                    : new Vector3(-from.X + (((float)random.NextDouble() * 120f) - 60f), 0f, -from.Z);
                float top = new[] { 9f, 14f, TopSpeed }[i % 3];
                var flown = Fly(rocks, from, target, 10f, top, steer: true);
                flights++;
                Assert.True(flown.Arrived, $"field {seed}, flight {i} never arrived");
                touched += flown.Touched ? 1 : 0;
                straight += Fly(rocks, from, target, 10f, top, steer: false).Touched ? 1 : 0;
                worst = Math.Max(worst, flown.Way - flown.Straight);
            }
        }

        _output.WriteLine($"{flights} flights: {touched} touched a rock, {straight} on the straight course; the longest detour {worst:0} units.");
        Assert.True(straight > flights / 10, $"only {straight} of {flights} straight courses meet a rock: the test shows nothing");
        Assert.Equal(0, touched);
        Assert.True(worst < 80f, $"a detour of {worst:0} units");
    }

    [Fact]
    public void AWeaponsDistance_IsExactInRange_AndCostsNoBlockBeyondIt()
    {
        var all = RockShape.Build(new RockRecipe(4711, 7, AsteroidRocks.Stony, 0)).ToDictionary(b => b.Key, _ => new BlockId(1));
        var cells = new CountingCells(all.Where(c => c.Key.X > 1).ToDictionary(c => c.Key, c => c.Value)); // half mined: the middle is not the old one
        var (centre, half) = BoxOf(cells.Inner);
        int exact = 0, skipped = 0;
        foreach (float range in new[] { 40f, 60f })
        {
            for (int i = 0; i < 400; i++)
            {
                float far = 5f + (i * 1.5f);
                var from = new Vector3f(centre.X + ((float)Math.Cos(i) * far), centre.Y + ((float)Math.Sin(i * 3) * far * 0.3f), centre.Z + ((float)Math.Sin(i) * far));
                Assert.True(RockAim.TryHit(cells.Inner, centre, from, Vector3f.Zero, out _, out var point));
                float real = (float)Math.Sqrt(point.DistanceSquared(from));
                cells.Looks = 0;
                float told = RockAim.Distance(cells, centre, half, from, range, -1f);
                Assert.Equal(real <= range, told <= range);
                if (cells.Looks > 0)
                {
                    Assert.Equal(real, told);
                    Assert.True(far <= range + 20f, $"{cells.Looks} look-ups for a rock {far:0} away");
                    exact++;
                }
                else
                {
                    skipped++;
                }
            }
        }

        Assert.True(exact > 20 && skipped > 600, $"{exact} measured, {skipped} skipped");
        Assert.Equal(-1f, RockAim.Distance(new Dictionary<Vector3i, BlockId>(), centre, half, centre, 60f, -1f));
    }

    [Fact]
    public void TheFlightView_UsesBoth()
    {
        string Script(string name) => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", name));
        string flight = Script("SpaceView.Flight.cs"), rocks = Script("SpaceView.Rocks.cs");
        Assert.Contains("apTarget = BesideRocks(at, ", flight);
        Assert.Contains("RoundRocks(at, ", flight);
        Assert.Contains("RockAim.Distance(rock.Cells, ", rocks);
        int off = rocks.IndexOf("!RockViewRules.HasSkin(tier, extent)", StringComparison.Ordinal);
        Assert.Contains("vs.Far = false;", rocks.Substring(off, 500)); // the preset went down while the rock was a skin
    }

    // ---------------------------------------------------------------- a field and a ship

    private sealed record Body(Vector3 Place, Dictionary<Vector3i, BlockId> Cells)
    {
        private readonly (Vector3f Centre, float Half) _box = BoxOf(Cells);

        public float HalfDiagonal => _box.Half;

        public Vector3 Middle => Place + new Vector3(_box.Centre.X, _box.Centre.Y, _box.Centre.Z) - (Vector3.One * 0.5f);

        public bool Touches(Vector3 ship)
        {
            var p = ship - Place + (Vector3.One * 0.5f); // a cell is drawn around its number
            return (ship - Middle).Length() < HalfDiagonal + RockKeepOut.ShipRadius
                && VoxelSurface.TryNearest(Cells, new Vector3f(p.X, p.Y, p.Z), RockKeepOut.ShipRadius, out _, out _);
        }
    }

    private static Dictionary<Vector3i, BlockId> BoxOf(int radius)
        => RockShape.Build(new RockRecipe(9, radius, AsteroidRocks.Stony, 0)).ToDictionary(b => b.Key, _ => new BlockId(1));

    private static (Vector3f Centre, float Half) BoxOf(Dictionary<Vector3i, BlockId> cells)
    {
        int x0 = cells.Keys.Min(c => c.X), x1 = cells.Keys.Max(c => c.X) + 1, y0 = cells.Keys.Min(c => c.Y), y1 = cells.Keys.Max(c => c.Y) + 1;
        int z0 = cells.Keys.Min(c => c.Z), z1 = cells.Keys.Max(c => c.Z) + 1;
        return (new Vector3f((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, y1 - y0, z1 - z0).Length() * 0.5f);
    }

    private static Body[] Field(uint seed)
    {
        var site = new AsteroidFieldSite { HalfX = AsteroidFieldPlanner.HalfWidth, HalfZ = AsteroidFieldPlanner.HalfLength };
        var recipes = AsteroidFieldRules.Rocks(seed, AsteroidFieldRules.NormalRocks);
        var places = AsteroidFieldPlanner.Places(site, recipes, seed);
        return Enumerable.Range(0, recipes.Count).Where(i => places[i] is not null)
            .Select(i => new Body(new Vector3(places[i]!.Value.X, places[i]!.Value.Y, places[i]!.Value.Z),
                RockShape.Build(recipes[i]).ToDictionary(b => b.Key, _ => new BlockId(1)))).ToArray();
    }

    /// <summary>The helm as SpaceView flies it: the nose turns at 60 and 45 degrees a second, thrust builds up in 0.4 seconds.</summary>
    private static (bool Arrived, bool Touched, float Way, float Straight) Fly(Body[] rocks, Vector3 at, Vector3 target, float arrive, float top, bool steer)
    {
        const float Dt = 1f / 30f;
        var to = Vector3.Normalize(target - at);
        float straight = (target - at).Length(), way = 0f, yaw = MathF.Atan2(to.X, to.Z), pitch = MathF.Asin(to.Y);
        var speed = to * top;
        bool touched = false;
        for (float t = 0f; t < (straight * 2f / top) + 20f; t += Dt)
        {
            var goal = target;
            foreach (var rock in rocks)
            {
                goal = steer ? RockCourse.Reachable(at, goal, rock.Middle, rock.HalfDiagonal) : goal;
            }

            if ((goal - at).Length() <= arrive)
            {
                return (true, touched, way, straight);
            }

            var course = new RockCourse(at, goal);
            foreach (var rock in rocks.Where(_ => steer))
            {
                course.Look(rock.Middle, rock.HalfDiagonal);
            }

            to = Vector3.Normalize(course.Point - at);
            float turn = MathF.IEEERemainder(MathF.Atan2(to.X, to.Z) - yaw, MathF.PI * 2f), most = MathF.PI / 3f * Dt;
            yaw += Math.Clamp(turn, -most, most);
            pitch += Math.Clamp(Math.Clamp(MathF.Asin(Math.Clamp(to.Y, -1f, 1f)), -1.396f, 1.396f) - pitch, -MathF.PI / 4f * Dt, MathF.PI / 4f * Dt);
            var want = (new Vector3(MathF.Sin(yaw) * MathF.Cos(pitch), MathF.Sin(pitch), MathF.Cos(yaw) * MathF.Cos(pitch)) * top) - speed;
            float build = top * Dt / 0.4f;
            speed += want.Length() > build ? Vector3.Normalize(want) * build : want;
            at += speed * Dt;
            way += top * Dt;
            touched |= rocks.Any(r => r.Touches(at));
        }

        return (false, touched, way, straight);
    }

    private sealed class CountingCells : IReadOnlyDictionary<Vector3i, BlockId>
    {
        public CountingCells(Dictionary<Vector3i, BlockId> inner) => Inner = inner;

        public Dictionary<Vector3i, BlockId> Inner { get; }

        public int Looks { get; set; }

        public int Count => Inner.Count;

        public IEnumerable<Vector3i> Keys
        {
            get
            {
                Looks += Inner.Count;
                return Inner.Keys;
            }
        }

        public IEnumerable<BlockId> Values => Inner.Values;

        public BlockId this[Vector3i key] => Inner[key];

        public bool ContainsKey(Vector3i key)
        {
            Looks++;
            return Inner.ContainsKey(key);
        }

        public bool TryGetValue(Vector3i key, [MaybeNullWhen(false)] out BlockId value)
        {
            Looks++;
            return Inner.TryGetValue(key, out value);
        }

        public IEnumerator<KeyValuePair<Vector3i, BlockId>> GetEnumerator() => Inner.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => Inner.GetEnumerator();
    }
}
