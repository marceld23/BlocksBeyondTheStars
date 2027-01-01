// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>Where a system's asteroid field lies. Every length is in flight units with the star at the origin (the star map's
/// system units × <see cref="SystemBodyLayout.FlightViewScale"/>).</summary>
public sealed class AsteroidFieldSite
{
    /// <summary>The field's name in the save: its asteroid's body id, or <c>sys:</c> + the system for a field without one.</summary>
    public string Key { get; init; } = string.Empty;

    /// <summary>The asteroid in the middle of the field; "" for a field without one.</summary>
    public string BodyId { get; init; } = string.Empty;

    public float X { get; init; }

    public float Z { get; init; }

    /// <summary>Half the field's extent along X and Z.</summary>
    public float HalfX { get; init; }

    public float HalfZ { get; init; }

    /// <summary>The share of its area that is free of planets, stations and whatever else has its place there.</summary>
    public float FreeShare { get; init; }

    internal List<AsteroidFieldPlanner.Obstacle> Obstacles { get; init; } = new();
}

/// <summary>
/// #4922: puts one asteroid field into a rolled star system — around the asteroid with the most free space, or beside a planet
/// in a system without one. No body moves. The field lies in the flight plane, and a straight column above and below every
/// planet, moon, station, wreck, debris field, wormhole and the star stays clear of rocks. Same system and seed, same field:
/// only the bodies the generator made count here (<see cref="IsGenerated"/>). What comes and goes with the game — a player's
/// station, an old or giant wreck — must not move the field; the rocks in its way are left out of a flight instead.
/// </summary>
public static class AsteroidFieldPlanner
{
    /// <summary>Half the short and the long side of a field.</summary>
    public const float HalfWidth = 120f;

    /// <inheritdoc cref="HalfWidth"/>
    public const float HalfLength = 200f;

    /// <summary>How far above and below the flight plane the middle of a rock can lie.</summary>
    public const float HalfHeight = 45f;

    /// <summary>The space between the surfaces of two rocks — wide enough for a big ship.</summary>
    public const float Gap = 25f;

    /// <summary>The school club's asteroid keeps its own rocks.</summary>
    private const string SchoolClubAsteroid = "asteroid_kuba_w";

    /// <summary>The free room around a station, and around a giant wreck.</summary>
    public const float StationRoom = 65f;

    /// <inheritdoc cref="StationRoom"/>
    public const float GiantWreckRoom = 170f;

    private const float Scale = SystemBodyLayout.FlightViewScale;
    private const int TriesPerRock = 120;

    internal readonly record struct Obstacle(float X, float Z, float Radius);

    /// <summary>Picks the place of the system's field; null for a system without bodies.</summary>
    /// <param name="system">A rolled system.</param>
    /// <param name="drawnDiameterOf">How big a body is drawn in the flight space.</param>
    /// <param name="more">Further things to keep clear of, in flight units with the star at the origin (wormholes).</param>
    public static AsteroidFieldSite? Site(StarSystem system, Func<CelestialBody, float> drawnDiameterOf, IEnumerable<(float X, float Z, float Radius)>? more = null)
    {
        if (system is null)
        {
            throw new ArgumentNullException(nameof(system));
        }

        var others = Obstacles(system, drawnDiameterOf ?? throw new ArgumentNullException(nameof(drawnDiameterOf)), more);
        AsteroidFieldSite? best = null;
        foreach (var body in system.Bodies)
        {
            if (body.Kind != CelestialKind.AsteroidField || body.PlanetType == SchoolClubAsteroid)
            {
                continue;
            }

            // The field's own asteroid needs less room than one it only passes: the rocks are to be close around it.
            float x = Round(body.SystemX * Scale), z = Round(body.SystemZ * Scale);
            var obstacles = others.Where(o => o.X != x || o.Z != z).ToList();
            obstacles.Add(new Obstacle(x, z, Math.Max(26f, (drawnDiameterOf(body) * 0.5f) + 16f)));
            Consider(ref best, body.Id, body.Id, x, z, obstacles);
        }

        return best ?? BesidePlanet(system, others);
    }

    /// <summary>A system without an asteroid: a free place about 250 units from a planet.</summary>
    private static AsteroidFieldSite? BesidePlanet(StarSystem system, List<Obstacle> obstacles)
    {
        AsteroidFieldSite? best = null;
        foreach (var body in system.Bodies)
        {
            if (body.Kind != CelestialKind.Planet)
            {
                continue;
            }

            foreach (var (dx, dz) in new[] { (250f, 0f), (-250f, 0f), (0f, 250f), (0f, -250f), (177f, 177f), (-177f, 177f), (177f, -177f), (-177f, -177f) })
            {
                Consider(ref best, "sys:" + system.Id, string.Empty,
                    Round(body.SystemX * Scale) + dx, Round(body.SystemZ * Scale) + dz, obstacles);
            }
        }

        return best;
    }

    private static void Consider(ref AsteroidFieldSite? best, string key, string bodyId, float x, float z, List<Obstacle> obstacles)
    {
        foreach (bool alongX in new[] { false, true })
        {
            float halfX = alongX ? HalfLength : HalfWidth, halfZ = alongX ? HalfWidth : HalfLength;
            float free = FreeShare(x, z, halfX, halfZ, obstacles);
            if (best is null || free > best.FreeShare)
            {
                best = new AsteroidFieldSite { Key = key, BodyId = bodyId, X = x, Z = z, HalfX = halfX, HalfZ = halfZ, FreeShare = free, Obstacles = obstacles };
            }
        }
    }

    private static float FreeShare(float x, float z, float halfX, float halfZ, List<Obstacle> obstacles)
    {
        const float Step = 20f;
        int free = 0, all = 0;
        for (float dx = -halfX + (Step / 2); dx < halfX; dx += Step)
        {
            for (float dz = -halfZ + (Step / 2); dz < halfZ; dz += Step)
            {
                all++;
                free += Clear(x + dx, z + dz, 0f, obstacles) ? 1 : 0;
            }
        }

        return free / (float)all;
    }

    private static bool Clear(float x, float z, float radius, List<Obstacle> obstacles)
    {
        foreach (var o in obstacles)
        {
            float dx = x - o.X, dz = z - o.Z, r = o.Radius + radius;
            if ((dx * dx) + (dz * dz) < r * r)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The places of the field's first <paramref name="recipes"/> rocks, star at the origin. A rock that finds no room is
    /// left out (null), so the others keep their numbers.</summary>
    public static Vector3f?[] Places(AsteroidFieldSite site, IReadOnlyList<RockRecipe> recipes, uint seed)
    {
        if (site is null)
        {
            throw new ArgumentNullException(nameof(site));
        }

        uint state = (seed ^ 0x9E3779B9u) | 1u;
        var places = new Vector3f?[recipes.Count];

        // The big ones first: they are the hardest to seat.
        foreach (int i in Enumerable.Range(0, recipes.Count).OrderBy(i => i < AsteroidFieldRules.NearRocks ? 0 : 1)
                     .ThenByDescending(i => recipes[i].Radius).ThenBy(i => i))
        {
            for (int t = 0; t < TriesPerRock && places[i] is null; t++)
            {
                var at = i < AsteroidFieldRules.NearRocks
                    ? NearPlace(site, ref state)
                    : new Vector3f(site.X + Around(site.HalfX, ref state), Around(HalfHeight, ref state), site.Z + Around(site.HalfZ, ref state));
                if (Clear(at.X, at.Z, recipes[i].Radius, site.Obstacles) && Apart(at, recipes[i].Radius, recipes, places))
                {
                    places[i] = at;
                }
            }
        }

        return places;
    }

    /// <summary>A place 30 to 60 units from the field's middle, so whoever lands or arrives there has rocks at hand.</summary>
    private static Vector3f NearPlace(AsteroidFieldSite site, ref uint state)
    {
        float x = Around(60f, ref state), z = Around(60f, ref state);
        float d = (x * x) + (z * z);
        return d is >= 900f and <= 3600f
            ? new Vector3f(site.X + x, Around(14f, ref state), site.Z + z)
            : new Vector3f(site.X, 0f, site.Z); // in the asteroid itself: refused
    }

    private static bool Apart(Vector3f at, int radius, IReadOnlyList<RockRecipe> recipes, Vector3f?[] places)
    {
        for (int i = 0; i < places.Length; i++)
        {
            if (places[i] is { } other)
            {
                float d = Gap + radius + recipes[i].Radius + 1f;
                if (at.DistanceSquared(other) < d * d)
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>A number between -half and half in steps of a tenth.</summary>
    private static float Around(float half, ref uint state)
    {
        int steps = (int)(half * 10f);
        return ((int)(RockShape.Next(ref state) % (uint)((2 * steps) + 1)) - steps) / 10f;
    }

    private static float Round(float v) => (float)Math.Round(v, 1);

    /// <summary>Whether the generator made this body: its id starts with its system's.</summary>
    public static bool IsGenerated(StarSystem system, CelestialBody body)
        => system is not null && body is not null && body.Id.StartsWith(system.Id + "-", StringComparison.Ordinal);

    private static List<Obstacle> Obstacles(StarSystem system, Func<CelestialBody, float> drawnDiameterOf, IEnumerable<(float X, float Z, float Radius)>? more)
    {
        var list = new List<Obstacle> { new(0f, 0f, 58f) }; // the star
        foreach (var body in system.Bodies.Where(b => IsGenerated(system, b)))
        {
            float x = body.SystemX * Scale, z = body.SystemZ * Scale;
            switch (body.Kind)
            {
                case CelestialKind.Planet:
                    AddPlanet(list, system, body, drawnDiameterOf);
                    break;
                case CelestialKind.Moon when system.Bodies.Any(p => p.Kind == CelestialKind.Planet && p.Id == body.ParentId):
                    break; // with its planet
                case CelestialKind.Moon:
                case CelestialKind.AsteroidField:
                    list.Add(World(x, z, drawnDiameterOf(body)));
                    break;
                case CelestialKind.Wreck:
                    list.Add(new Obstacle(Round(x), Round(z), 50f));
                    break;
                default: // stations, debris fields
                    list.Add(new Obstacle(Round(x), Round(z), StationRoom));
                    break;
            }
        }

        foreach (var (x, z, radius) in more ?? Array.Empty<(float, float, float)>())
        {
            list.Add(new Obstacle(Round(x), Round(z), radius));
        }

        return list;
    }

    /// <summary>A world with the rocks that drift around its launch point.</summary>
    private static Obstacle World(float x, float z, float diameter) => new(Round(x), Round(z), Math.Max(65f, (diameter * 0.5f) + 30f));

    /// <summary>A planet and its moons. The flight space draws a moon further out than the star map has it, each in a ring of its
    /// own (<see cref="SystemBodyLayout.NextMoonOrbit"/>).</summary>
    private static void AddPlanet(List<Obstacle> list, StarSystem system, CelestialBody planet, Func<CelestialBody, float> drawnDiameterOf)
    {
        float px = planet.SystemX * Scale, pz = planet.SystemZ * Scale;
        float planetRadius = drawnDiameterOf(planet) * 0.5f;
        list.Add(World(px, pz, planetRadius * 2f));
        float lastOrbit = 0f, lastRadius = 0f;
        foreach (var moon in system.Bodies.Where(b => b.Kind == CelestialKind.Moon && b.ParentId == planet.Id))
        {
            float radius = drawnDiameterOf(moon) * 0.5f;
            float dx = (moon.SystemX - planet.SystemX) * Scale, dz = (moon.SystemZ - planet.SystemZ) * Scale;
            float there = (float)Math.Sqrt((dx * dx) + (dz * dz));
            float orbit = Math.Max(there, lastOrbit > 0f
                ? SystemBodyLayout.NextMoonOrbit(planetRadius, radius, lastOrbit, lastRadius)
                : SystemBodyLayout.MinOrbitFor(planetRadius, radius));
            float k = there > 0.001f ? orbit / there : 1f;
            list.Add(World(px + (dx * k), pz + (dz * k), radius * 2f));
            lastOrbit = orbit;
            lastRadius = radius;
        }
    }
}
