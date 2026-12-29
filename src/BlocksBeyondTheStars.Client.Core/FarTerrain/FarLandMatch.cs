// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.Client.FarTerrain;

/// <summary>A rectangle of world columns, both ends included.</summary>
public readonly struct GroundRect
{
    public GroundRect(int minX, int minZ, int maxX, int maxZ)
    {
        MinX = minX;
        MinZ = minZ;
        MaxX = maxX;
        MaxZ = maxZ;
    }

    public int MinX { get; }

    public int MinZ { get; }

    public int MaxX { get; }

    public int MaxZ { get; }
}

/// <summary>Whether land that was built from what the client knows of a body is the land the server describes (#4792), and where
/// the two differ: the server also knows the levelled ground of the landing pads and settlements.</summary>
public static class FarLandMatch
{
    /// <summary>The world number of land no server has opened yet.</summary>
    public const int NoWorld = -1;

    /// <summary>How far levelled ground changes the land around it: lone great trees keep this clear of a pad.</summary>
    private const int Margin = 24;

    /// <summary>Whether two descriptions give the same landscape, apart from its levelled ground.</summary>
    public static bool SameLand(FarTerrainWorldInfo? a, FarTerrainWorldInfo? b)
        => a != null && b != null && !a.Void && !b.Void
            && a.LocationId == b.LocationId && a.PlanetType == b.PlanetType && a.Circumference == b.Circumference
            && a.Cratered == b.Cratered && a.ContinentsEnabled == b.ContinentsEnabled && a.LavaCoreVolcanoes == b.LavaCoreVolcanoes
            && a.TerrainGeneration == b.TerrainGeneration && a.StartBody == b.StartBody && a.NoPlants == b.NoPlants;

    /// <summary>The ground around every pad and every reserved site that only one of the two descriptions has.</summary>
    public static List<GroundRect> ChangedGround(FarTerrainWorldInfo a, FarTerrainWorldInfo b)
    {
        var rects = new List<GroundRect>();
        AddUnlike(a.Pads, b.Pads, FarTerrainWorldInfo.PadStride, PadGround, rects);
        AddUnlike(a.Sites, b.Sites, FarTerrainWorldInfo.SiteStride, SiteGround, rects);
        return rects;
    }

    /// <summary>Whether a patch shows any of this ground, across both seams of the world.</summary>
    public static bool Touches(FarPatchKey key, IReadOnlyList<GroundRect> rects, int circumference, int latitudePeriod)
    {
        // The normals and steps at a patch's rim come from one more cell all around.
        int cell = FarTerrainLayout.CellSize(key.Level);
        int minX = key.OriginX - cell, minZ = key.OriginZ - cell, size = FarTerrainLayout.PatchSize(key.Level) + (2 * cell);
        foreach (var rect in rects)
        {
            if (Overlap(minX, minX + size, rect.MinX, rect.MaxX, circumference) && Overlap(minZ, minZ + size, rect.MinZ, rect.MaxZ, latitudePeriod))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>What the client knows of a body before the server has opened its world. <paramref name="noPlants"/> is an option of the
    /// whole save, so the last world's answer holds here too.</summary>
    public static FarTerrainWorldInfo FromBody(NetBody body, bool cratered, TerrainSettings terrain, bool noPlants)
        => new FarTerrainWorldInfo
        {
            WorldId = NoWorld,
            LocationId = body.Id,
            PlanetType = body.PlanetType ?? string.Empty,
            Circumference = BodySize.CircumferenceOf(body),
            Cratered = cratered,
            ContinentsEnabled = terrain.Continents,
            LavaCoreVolcanoes = terrain.LavaCoreVolcanoes,
            TerrainGeneration = terrain.Generation,
            StartBody = terrain.IsStartBody(body.Id),
            NoPlants = noPlants,
        };

    private static bool Overlap(int minA, int maxA, int minB, int maxB, int period)
    {
        double apart = (minA + (double)maxA - minB - maxB) * 0.5;
        if (period > 0)
        {
            apart -= period * Math.Round(apart / period);
        }

        return Math.Abs(apart) <= ((maxA - (double)minA) + (maxB - (double)minB)) * 0.5;
    }

    private static void AddUnlike(int[]? a, int[]? b, int stride, Func<int[], int, GroundRect> ground, List<GroundRect> into)
    {
        a ??= Array.Empty<int>();
        b ??= Array.Empty<int>();
        AddMissing(a, b, stride, ground, into);
        AddMissing(b, a, stride, ground, into);
    }

    private static void AddMissing(int[] from, int[] other, int stride, Func<int[], int, GroundRect> ground, List<GroundRect> into)
    {
        var known = new HashSet<(int, int, int, int, int, int, int, int)>();
        for (int o = 0; o + stride <= other.Length; o += stride)
        {
            known.Add(Entry(other, o));
        }

        for (int o = 0; o + stride <= from.Length; o += stride)
        {
            if (!known.Contains(Entry(from, o)))
            {
                into.Add(ground(from, o));
            }
        }
    }

    private static (int, int, int, int, int, int, int, int) Entry(int[] v, int o)
        => (v[o], v[o + 1], v[o + 2], v[o + 3], v[o + 4], v[o + 5], v[o + 6], v[o + 7]);

    private static GroundRect PadGround(int[] v, int o)
    {
        int reach = Math.Max(v[o + 3], Math.Max(v[o + 5], v[o + 6])) + Margin;
        return new GroundRect(v[o] - reach, v[o + 1] - reach, v[o] + reach, v[o + 1] + reach);
    }

    private static GroundRect SiteGround(int[] v, int o)
    {
        int reach = v[o + 5] + Margin;
        return new GroundRect(v[o] - reach, v[o + 1] - reach, v[o] + v[o + 2] + reach, v[o + 1] + v[o + 3] + reach);
    }
}
