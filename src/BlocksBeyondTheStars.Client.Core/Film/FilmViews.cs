// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Numerics;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.Client.Film;

/// <summary>A camera the landscape set is cut for.</summary>
public sealed class FilmView
{
    /// <param name="shot">The shot it belongs to.</param>
    /// <param name="pose">The camera, in the set's blocks.</param>
    public FilmView(string shot, FilmPose pose) => (Shot, Pose) = (shot, pose);

    public string Shot { get; }

    public FilmPose Pose { get; }

    /// <summary>Whether the town stands in this shot.</summary>
    public bool Town => FilmViews.HasTown(Shot);
}

/// <summary>Where and how the settlement planner builds the town of the film.</summary>
public sealed class FilmTownSite
{
    /// <summary>The west and the south side of its box, blocks, and the box's side.</summary>
    public int X { get; set; }

    public int Z { get; set; }

    public int Extent { get; set; }

    /// <summary>The settlement's size, and its kit in <c>data/structure_kits.json</c>.</summary>
    public string Tier { get; set; } = string.Empty;

    public string Kit { get; set; } = string.Empty;

    public long Seed { get; set; }

    /// <summary>The block of its ground.</summary>
    public string Surface { get; set; } = string.Empty;

    /// <summary>The side of the box towards the sea (0 south, 1 north, 2 west, 3 east).</summary>
    public int WaterSide { get; set; }
}

/// <summary>
/// Where the cameras of the film's second half may stand. <c>Tools filmset bake</c> cuts the set to these views and to the shots of
/// <see cref="IntroFilm.Surface"/>: after a camera has been moved, bake again or let <c>filmset check</c> say that nothing is missing.
/// Coordinates are blocks of the showcase planet, the sea lies at y 74, z is north and the sun rises over the water in the
/// north-north-west (<see cref="SunriseYaw"/>).
/// </summary>
public static class FilmViews
{
    /// <summary>How far from its cameras the set is made of blocks; from there on the far land takes over. The full set reaches a little
    /// further than the game's default view (128 blocks).</summary>
    public const float Reach = 144f, SmallReach = 80f;

    /// <summary>The way to the rising sun: degrees to the right of z.</summary>
    public const float SunriseYaw = -20f;

    /// <summary>The way to the setting sun and to the last light after it.</summary>
    public const float SunsetYaw = 160f;

    /// <summary>The middle of the ship when it stands on the beach, nose to the north or to the south.</summary>
    public static readonly Vector3 Landing = new Vector3(944.5f, 80f, 219f);

    /// <summary>The town of the last shot.</summary>
    public static readonly FilmTownSite Town = new FilmTownSite
    {
        X = 938,
        Z = 232,
        Extent = 44,
        Tier = "village",
        Kit = "village_grown_2",
        Seed = 7L,
        Surface = "sand",
        WaterSide = 1,
    };

    /// <summary>In how many steps its lights go on.</summary>
    public const int TownSteps = 8;

    /// <summary>The name of the shot the town stands in.</summary>
    public const string TownShot = "town";

    public static bool HasTown(string shot) => shot.StartsWith(TownShot, StringComparison.Ordinal);

    /// <summary>
    /// The pictures the land was chosen for, one or two of every shot (<see cref="GroundShots"/>). The way down leaves the cloud over the
    /// lagoon; the shore looks north over it, first with the bush in the lower part of the picture, then above it; the meadow looks past the animal at
    /// the water's edge out to sea, where the sun comes up; the landing looks up the beach into the low sun, beside the ship; the town is
    /// seen from the water in the north, with the last light behind it.
    /// </summary>
    public static IReadOnlyList<FilmView> All { get; } = new[]
    {
        View("descent", 925f, 122f, 28f, 16f, -15f, 50f),
        View("descent", 944f, 90f, 122f, 11f, -6f, 50f),
        View("shore", 950.8f, 78f, 168.7f, 10f, 6f, 45f),
        View("shore", 950.5f, 81f, 168.2f, 9f, 8f, 45f),
        View("meadow", 991.65f, 78.1f, 265.35f, -22f, -4f, 38f),
        View("landing", 961.5f, 79.6f, 193.5f, -29f, 6f, 42f),
        View(TownShot, 952f, 76.5f, 306f, 165f, 5f, 45f),
        View(TownShot, 952f, 77f, 306.5f, 165f, 34f, 45f),
    };

    /// <summary>Where the animal of the meadow stands, on the ground.</summary>
    public static readonly Vector3 Animal = new Vector3(989.3f, 75f, 275f);

    /// <summary>The lowest block of the bush's rock.</summary>
    private const int Bed = 66;

    /// <summary>What was added to the generated land by hand: a bush on a rock in the lagoon, for the camera to rise from behind. The rock
    /// goes down to <see cref="Bed"/>; the baker leaves out what lies in the ground there.</summary>
    public static IEnumerable<(Vector3i At, string Key)> Dressing()
    {
        foreach (int i in new[] { 1, 2, 4, 5, 6, 7, 8, 9, 10, 11, 13, 14 })
        {
            for (int y = Bed; y < 74; y++)
            {
                yield return (new Vector3i(949 + (i % 4), y, 172 + (i / 4)), "moss_stone");
            }
        }

        for (int i = 0; i < 48; i++)
        {
            int x = i % 4, y = i / 16, z = i / 4 % 4;
            bool corner = x is 0 or 3 && z is 0 or 3;
            if (y == 0)
            {
                yield return (new Vector3i(949 + x, 74, 172 + z), "moss_stone");
            }

            if (!corner || y == 1)
            {
                yield return (new Vector3i(949 + x, 75 + y, 172 + z), x == 1 && z == 1 && y < 2 ? "wood_log" : "tree_leaves");
            }
        }
    }

    private static FilmView View(string shot, float x, float y, float z, float yaw, float pitch, float lens)
        => new FilmView(shot, new FilmPose(new Vector3(x, y, z), FilmLens.Way(yaw, pitch), lens));
}
