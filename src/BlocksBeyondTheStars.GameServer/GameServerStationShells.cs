// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Keeps a player's station out of the planets (#4757). A station is stored at its spot in the flight scene of the body it was
/// built from, so when the planets moved farther from their star, a neighbour planet could come to stand where a station already
/// was: hidden in the globe, and nobody could build on it from outside, because ship and suit are held at the planet's keep-out
/// shell. Such a station is moved sideways out of the shell when it is loaded.
/// </summary>
internal static class StationShell
{
    /// <summary>How far a hull may stand in a keep-out shell before it is moved. A suit is held at the shell and builds 6 units
    /// ahead of it (the client's <c>EvaReach</c>), so a hull built from outside never stands deeper.</summary>
    internal const float Allowed = 7f;

    /// <summary>Clear space left between the shell and a moved hull, enough to fly around it.</summary>
    internal const float Room = 10f;

    /// <summary>The distance from a planet's middle to the nearest point of a hull box around <paramref name="at"/>.</summary>
    internal static float Distance(Vector3f at, Vector3f half, Vector3f planet)
    {
        float dx = MathF.Max(0f, MathF.Abs(at.X - planet.X) - half.X);
        float dy = MathF.Max(0f, MathF.Abs(at.Y - planet.Y) - half.Y);
        float dz = MathF.Max(0f, MathF.Abs(at.Z - planet.Z) - half.Z);
        return MathF.Sqrt((dx * dx) + (dy * dy) + (dz * dz));
    }

    /// <summary>Where a hull belongs that stands in a planet's shell: straight out of it in the x-z plane, at its own height.
    /// The same spot when it does not stand in the shell (<see cref="Allowed"/>).</summary>
    internal static Vector3f Clear(Vector3f at, Vector3f half, Vector3f planet, float planetRadius)
    {
        float shell = planetRadius + SystemBodyLayout.KeepOutMargin;
        if (Distance(at, half, planet) >= shell - Allowed)
        {
            return at;
        }

        float dx = at.X - planet.X, dz = at.Z - planet.Z;
        float from = MathF.Sqrt((dx * dx) + (dz * dz));
        if (from < 0.01f)
        {
            // Right above or below the middle: towards the launch body, the middle of the scene.
            (dx, dz, from) = (-planet.X, -planet.Z, MathF.Sqrt((planet.X * planet.X) + (planet.Z * planet.Z)));
        }

        (dx, dz) = from > 0.01f ? (dx / from, dz / from) : (1f, 0f);
        float near = 0f, far = shell + Room + half.X + half.Z; // at that distance the box is clear in every direction
        Vector3f At(float move) => new(at.X + (dx * move), at.Y, at.Z + (dz * move));
        for (int i = 0; i < 24; i++)
        {
            float middle = (near + far) * 0.5f;
            if (Distance(At(middle), half, planet) < shell + Room)
            {
                near = middle;
            }
            else
            {
                far = middle;
            }
        }

        return At(far);
    }
}

/// <summary>The server's side of <see cref="StationShell"/>: which planets stand in a station's scene. No state here (ADR 0019).</summary>
public sealed partial class GameServer
{
    /// <summary>
    /// Moves a stored station out of a planet of its system that stands on it, and saves the new spot. Once moved it is clear, so
    /// the next start leaves it alone. The planet a launch moon orbits is skipped: it is drawn at a distance of its own that did
    /// not change. Moons are skipped too, since the server only estimates their spots; their shells are small enough to board
    /// a station inside from outside.
    /// </summary>
    private void KeepStationOutOfPlanets(StoredSpaceStructure row, SpaceStructure station)
    {
        if (_galaxy.FindBody(row.Location) is not { } home || station.Cells.Count == 0)
        {
            return;
        }

        var (min, max) = station.CellBox();
        var half = new Vector3f((max.X - min.X + 1) / 2f, (max.Y - min.Y + 1) / 2f, (max.Z - min.Z + 1) / 2f);
        var spot = station.Position;
        foreach (var planet in _galaxy.AllBodies())
        {
            if (planet.SystemId == home.SystemId && planet.Kind == CelestialKind.Planet && planet.Id != home.Id && !IsHomeParent(home, planet))
            {
                float radius = VisibleDiameterOf(planet) * 0.5f;
                spot = StationShell.Clear(spot, half, PlanetInScene(home, planet, radius), radius);
            }
        }

        if (spot.Equals(station.Position))
        {
            return;
        }

        _log.Info($"Player station '{row.Name}' stood inside a planet; moved from {station.Position} to {spot}.");
        station.Position = spot;
        (row.PosX, row.PosY, row.PosZ) = (spot.X, spot.Y, spot.Z);
        _repo.SaveSpaceStructure(row);
    }
}
