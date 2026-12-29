// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Client.FarTerrain;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4792: land built ahead from the star map is the land the server describes, except where it levelled the ground.</summary>
public sealed class FarLandMatchTests
{
    private const int Around = 6000;
    private static readonly int Period = WorldConstants.LatitudePeriodFor(Around);

    private static FarTerrainWorldInfo Land() => new()
    {
        WorldId = 7,
        LocationId = "sys0-p1",
        PlanetType = "rocky",
        Circumference = Around,
        ContinentsEnabled = true,
        TerrainGeneration = 60,
    };

    private static int[] Pad(int x, int z, int radius = 12, int plateau = 0, int islet = 0) => new[] { x, z, 70, radius, 0, plateau, islet, 0 };

    [Fact]
    public void TheSameLandInAnotherWorldIsTheSame_OneChangedSettingIsNot()
    {
        var other = Land();
        other.WorldId = FarLandMatch.NoWorld;
        other.Pads = Pad(100, 100);
        other.Sites = new[] { 0, 0, 10, 10, 70, 4, 3, 3 };
        other.MaxTileRangeBlocks = 2368;
        Assert.True(FarLandMatch.SameLand(Land(), other));

        var changes = new Action<FarTerrainWorldInfo>[]
        {
            i => i.LocationId = "sys0-p2", i => i.PlanetType = "ice", i => i.Circumference += 32, i => i.Cratered = true, i => i.ContinentsEnabled = false,
            i => i.LavaCoreVolcanoes = true, i => i.TerrainGeneration++, i => i.StartBody = true, i => i.NoPlants = true, i => i.Void = true,
        };
        foreach (var change in changes)
        {
            var changed = Land();
            change(changed);
            Assert.False(FarLandMatch.SameLand(Land(), changed));
            Assert.False(FarLandMatch.SameLand(changed, Land()));
        }

        Assert.False(FarLandMatch.SameLand(null, Land()));
        Assert.False(FarLandMatch.SameLand(Land(), null));
        Assert.False(FarLandMatch.SameLand(new FarTerrainWorldInfo { Void = true }, new FarTerrainWorldInfo { Void = true }));
    }

    [Fact]
    public void AnAddedARemovedAndAMovedPadGiveTheirGround()
    {
        var a = Land();
        var b = Land();
        a.Pads = Pad(100, 100).Concat(Pad(900, 100)).ToArray();
        b.Pads = Pad(900, 100).Concat(Pad(100, 100)).ToArray();
        Assert.Empty(FarLandMatch.ChangedGround(a, b)); // the order says nothing

        b.Pads = Pad(100, 100);
        var removed = Assert.Single(FarLandMatch.ChangedGround(a, b));
        Assert.True(removed.MinX <= 900 - 12 - 16 && removed.MaxX >= 900 + 12 + 16 && removed.MinZ <= 100 - 28 && removed.MaxZ >= 128);
        Assert.Single(FarLandMatch.ChangedGround(b, a));

        b.Pads = Pad(100, 100).Concat(Pad(900, 140)).ToArray();
        Assert.Equal(2, FarLandMatch.ChangedGround(a, b).Count); // where it was and where it is

        b.Pads = Pad(100, 100).Concat(Pad(900, 100)).Concat(Pad(2000, 0, 12, 30, 44)).ToArray();
        var islet = Assert.Single(FarLandMatch.ChangedGround(a, b));
        Assert.True(islet.MaxX >= 2000 + 44 + 16);
    }

    [Fact]
    public void ASiteGivesItsRectangleAndItsSlope()
    {
        var b = Land();
        b.Sites = new[] { 200, 300, 40, 60, 70, 10, 3, 3 };
        var site = Assert.Single(FarLandMatch.ChangedGround(Land(), b));
        Assert.True(site.MinX <= 200 - 26 && site.MinZ <= 300 - 26 && site.MaxX >= 240 + 26 && site.MaxZ >= 360 + 26);
        b.Sites = null!;
        Assert.Empty(FarLandMatch.ChangedGround(Land(), b));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(FarTerrainLayout.CoarseLevel)]
    public void APatchIsTouchedAcrossBothSeams_AndOneFartherAwayIsNot(int level)
    {
        int size = FarTerrainLayout.PatchSize(level);
        var b = Land();
        b.Pads = Pad(4, -(Period / 2) + 4); // beside both seams
        var rects = FarLandMatch.ChangedGround(Land(), b);

        FarPatchKey At(int x, int z) => new(level, (int)Math.Floor(x / (double)size), (int)Math.Floor(z / (double)size));
        Assert.True(FarLandMatch.Touches(At(4, -(Period / 2) + 4), rects, Around, Period));
        Assert.True(FarLandMatch.Touches(At(Around - 8, -(Period / 2) + 4), rects, Around, Period)); // the other side of the X seam
        Assert.True(FarLandMatch.Touches(At(4, (Period / 2) - 8), rects, Around, Period)); // of the Z seam
        Assert.True(FarLandMatch.Touches(At((3 * Around) + 4, (2 * Period) - (Period / 2) + 4), rects, Around, Period)); // laps away

        var inland = Land();
        inland.Pads = Pad(size + (size / 2), size / 2);
        var ground = FarLandMatch.ChangedGround(Land(), inland);
        Assert.False(FarLandMatch.Touches(new FarPatchKey(level, 1 + ((size + 400) / size), 0), ground, Around, Period));
        Assert.False(FarLandMatch.Touches(At(4, 0), new List<GroundRect>(), Around, Period));
    }

    /// <summary>Against the real server: what the star map and the join say of the world gives the same patches as the server's own
    /// description, wherever <see cref="FarLandMatch.Touches"/> says the levelled ground is not in them.</summary>
    [Fact]
    public void PrebuiltPatch_EqualsTheRealOne()
    {
        var content = TestContent.Shared;
        using var h = new ClientServerHarness(content, c => c.ViewDistanceChunks = 2);
        FarTerrainWorldInfo? info = null;
        StarMapData? map = null;
        h.Client.FarTerrainWorldInfoReceived += m => info = m;
        h.Client.StarMapReceived += m => map = m;
        h.Join();
        var join = h.JoinAccepted!;
        h.Client.SendRequestStarMap();
        Assert.True(h.PumpUntil(() => info != null && map != null, 200), "the world info and the star map should arrive");

        var body = map!.Systems.SelectMany(s => s.Bodies).Single(b => b.Id == info!.LocationId);
        var planet = content.GetPlanet(body.PlanetType!)!;
        var terrain = new TerrainSettings(join.TerrainContinents, join.TerrainGeneration, join.TerrainLavaCoreVolcanoes, join.TerrainStartBody);
        var ahead = FarLandMatch.FromBody(body, body.Kind == "Moon" && planet.IsAirless, terrain, noPlants: false);
        Assert.True(FarLandMatch.SameLand(ahead, info), "the star map describes the same land as the server");
        Assert.NotEmpty(info!.Pads);

        var changed = FarLandMatch.ChangedGround(ahead, info);
        var before = FarTerrainSource.Create(content, join.WorldSeed, ahead)!;
        var real = FarTerrainSource.Create(content, join.WorldSeed, info)!;
        int same = 0, touched = 0;
        int period = WorldConstants.LatitudePeriodFor(info.Circumference);
        foreach (var key in Around3(info.Pads[0], info.Pads[1]))
        {
            if (FarLandMatch.Touches(key, changed, info.Circumference, period))
            {
                touched++;
                continue;
            }

            var a = Geometry(before, key, join.WorldSeed);
            var b = Geometry(real, key, join.WorldSeed);
            Assert.True(a.Positions.AsSpan().SequenceEqual(b.Positions) && a.Normals.AsSpan().SequenceEqual(b.Normals)
                && a.Colors.AsSpan().SequenceEqual(b.Colors) && a.Indices.AsSpan().SequenceEqual(b.Indices), $"{key} differs without touching levelled ground");
            same++;
        }

        Assert.True(same >= 6 && touched >= 3, $"{same} patches compared, {touched} touch the pads");
    }

    /// <summary>The patches of every level around a column.</summary>
    private static IEnumerable<FarPatchKey> Around3(int x, int z)
    {
        for (int level = 0; level <= FarTerrainLayout.CoarseLevel; level++)
            for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                {
                    int size = FarTerrainLayout.PatchSize(level);
                    yield return new FarPatchKey(level, (int)Math.Floor(x / (double)size) + dx, (int)Math.Floor(z / (double)size) + dz);
                }
    }

    private static FarPatchGeometry Geometry(FarTerrainSource source, FarPatchKey key, long seed)
    {
        var ground = FarTreePlan.GroundKeys(source.Planet).Select(k => TestContent.Shared.GetBlock(k)).Where(b => b != null).Select(b => b!.NumericId.Value).ToList();
        var trees = new FarTreePlan(0.02, ground, 0xFF00FF00, 0xFF0000FF, unchecked((int)seed), false, inWoods: true);
        return new FarPatchBuilder(key, 1024, source, trees: trees)
            .BuildGeometry(new FarTerrainOverlay(), (s, e, t) => ((uint)s.Surface << 16) | s.Block, trees, stepped: key.Level != FarTerrainLayout.CoarseLevel);
    }
}
