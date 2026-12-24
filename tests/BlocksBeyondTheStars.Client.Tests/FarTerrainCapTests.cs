// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Client.FarTerrain;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// Rock caps and pillar crowns of the far terrain stand on their stems. A far cell reads one column; a column that met only
/// the overhang became a slab a whole cell wide that hung in the air. Sky islands and arch bars still hang free.
/// </summary>
public sealed class FarTerrainCapTests
{
    private const long Seed = 4711;
    private const int Circumference = 9600;
    private const uint Grey = 0xFF808080u;
    private const int Extent = 1536; // the scanned square: this many blocks east, half as many north and south
    private static readonly GameContent Content = TestContent.Shared;

    private static FarTerrainSource Source(string planet) => FarTerrainSource.Create(Content, Seed, new FarTerrainWorldInfo
    {
        WorldId = 1,
        LocationId = "sys0-p1",
        PlanetType = planet,
        Circumference = Circumference,
        TerrainGeneration = WorldDescription.CurrentTerrainGeneration,
    })!;

    private static WorldGenerator Generator()
    {
        var generator = new WorldGenerator(Seed, Content);
        generator.SetTerrainGeneration(WorldDescription.CurrentTerrainGeneration);
        generator.SetWorldMode(Circumference, false, new List<LandingPadFlatten>(), "sys0-p1");
        return generator;
    }

    /// <summary>Every sampled column of the area with what it reports and the caps it notes.</summary>
    private static IEnumerable<(int X, int Z, FarSample Sample, FarFloat[] Floats, List<FarCap> Caps)> Scan(FarTerrainSource source, int cell)
    {
        for (int z = -Extent / 2; z < Extent / 2; z += cell)
            for (int x = 0; x < Extent; x += cell)
            {
                var floats = new FarFloat[FarTerrainSource.MaxFloats];
                var caps = new List<FarCap>();
                var sample = source.Sample(x, z, detail: cell == 8, floats, out int count, caps, cell);
                Array.Resize(ref floats, count);
                yield return (x, z, sample, floats, caps);
            }
    }

    /// <summary>The badlands are full of hoodoos: a cap five blocks wide on a stem three blocks wide.</summary>
    [Theory]
    [InlineData(8)]
    [InlineData(32)]
    public void ARockCap_StandsOnANarrowStem_AtItsOwnSize(int cell)
    {
        var generator = Generator();
        var planet = Content.GetPlanet("badlands")!;
        int found = 0;
        foreach (var (x, z, _, floats, caps) in Scan(Source("badlands"), cell))
        {
            Assert.DoesNotContain(floats, f => f.Kind == FarFloatKind.Solid && IsCap(generator, planet, x, z, f));
            foreach (var cap in caps.Where(c => !c.Bar))
            {
                found++;
                Assert.True(cap.Own, "a cap this small is never a slab per cell");
                Assert.InRange(cap.East - cap.West + 1, 1, 16);
                Assert.InRange(cap.First.HalfX, 1, 7);
                Assert.InRange(cap.First.HalfZ, 1, 7);
                Assert.True(cap.First.Foot < cap.Body.Bottom && cap.First.Top >= cap.Body.Bottom, $"the stem reaches the cap at ({x}, {z})");
                Assert.True(
                    cap.First.X >= cap.West - 1 && cap.First.X <= cap.East + 1 && cap.First.Z >= cap.South - 1 && cap.First.Z <= cap.North + 1,
                    $"the stem stands under its cap at ({x}, {z})");
                Assert.True(generator.SurfaceHeight(planet, cap.First.X, cap.First.Z) > cap.Land, $"there is a real stem at ({cap.First.X}, {cap.First.Z})");
            }
        }

        Assert.True(found >= (cell == 8 ? 40 : 3), $"the badlands should have rock caps in the scanned area ({found})");
    }

    /// <summary>A crown wide enough for the near cells stays their slabs and gets its pillar; in the coarse cells it is one body
    /// of its own size.</summary>
    [Fact]
    public void ACrown_KeepsItsSlabs_AndGetsItsPillar()
    {
        var generator = Generator();
        var planet = Content.GetPlanet("savanna")!;
        int crowns = 0, slabs = 0;
        foreach (var (x, z, _, floats, caps) in Scan(Source("savanna"), 8))
        {
            foreach (var cap in caps.Where(c => c.OnGround && c.East - c.West > 16))
            {
                crowns++;
                slabs += !cap.Own && floats.Any(f => f.Kind == FarFloatKind.Solid && f.Top == cap.Body.Top) ? 1 : 0;
                Assert.False(cap.Own, "a crown of several near cells keeps the outline they give it");
                Assert.True(cap.First.HalfX >= 2, "a pillar, not a hoodoo's stem");
                int rise = generator.SurfaceHeight(planet, cap.First.X, cap.First.Z) - cap.Land;
                Assert.True(rise >= (cap.Body.Bottom - cap.Land) / 2 - 1, $"the pillar at ({cap.First.X}, {cap.First.Z}) rises {rise}");
            }
        }

        Assert.True(crowns > 0, "the savanna should have a pillar island in the scanned area");
        Assert.Equal(crowns, slabs);
    }

    /// <summary>What hangs free in the world hangs free from afar: a sky island gets no stem.</summary>
    [Fact]
    public void ASkyIsland_GetsNoStem() => AssertUntouched("skylands", WorldGenerator.BandKind.Island);

    /// <summary>The bars of an arch cluster are rock in the air between their pillars, with nothing drawn under them.</summary>
    [Fact]
    public void AnArchBar_StaysFree() => AssertUntouched("rocky", WorldGenerator.BandKind.Rock);

    private static void AssertUntouched(string planetKey, WorldGenerator.BandKind kind)
    {
        var generator = Generator();
        var planet = Content.GetPlanet(planetKey)!;
        var source = Source(planetKey);
        var bands = new WorldGenerator.ColumnBand[WorldGenerator.MaxColumnBands];
        var plain = new FarFloat[FarTerrainSource.MaxFloats];
        int seen = 0;
        foreach (var (x, z, sample, floats, caps) in Scan(source, 8))
        {
            int n = generator.GetExtraBands(planet, x, z, bands);
            if (!bands.Take(n).Any(b => b.Kind == kind) || bands.Take(n).Any(b => b.Kind is WorldGenerator.BandKind.Cap or WorldGenerator.BandKind.Crown))
            {
                continue;
            }

            var before = source.Sample(x, z, detail: true, plain, out int count);
            Assert.Empty(caps);
            Assert.Equal(before.Top, sample.Top);
            Assert.Equal(plain.Take(count).Select(f => (f.Bottom, f.Top, f.Kind)), floats.Select(f => (f.Bottom, f.Top, f.Kind)));
            seen++;
        }

        Assert.True(seen >= 10, $"{planetKey} should have {kind} columns in the scanned area ({seen})");
    }

    /// <summary>The geometry of a patch with a hoodoo: its stem starts below the land and ends in the cap, both far narrower
    /// than a cell, on the near and on the coarse level, in steps and as a smooth grid.</summary>
    [Theory]
    [InlineData(0, true)]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void ThePatchDrawsTheStem_FromTheLandIntoTheCap(int level, bool stepped)
    {
        var source = Source("badlands");
        int cell = FarTerrainLayout.CellSize(level), size = FarTerrainLayout.PatchSize(level);
        var (_, _, _, _, caps) = Scan(source, cell).First(c => c.Caps.Count == 1 && c.Floats.Length == 0 && !c.Caps[0].Bar
            && Inside(c.Caps[0].First.X, size) && Inside(c.Caps[0].First.Z, size));
        var cap = caps[0];
        var key = new FarPatchKey(level, FloorDiv(cap.First.X, size), FloorDiv(cap.First.Z, size));
        var geo = Build(source, key, stepped);

        float offset = FarTerrainLayout.HeightOffset(level);
        float x = cap.First.X + 0.5f - key.OriginX, z = cap.First.Z + 0.5f - key.OriginZ, low = float.MaxValue, high = float.MinValue, wide = 0f;
        for (int v = geo.GridVertexCount; v < geo.TreeVertexStart; v++)
        {
            float dx = Math.Abs(geo.Positions[v * 3] - x), dz = Math.Abs(geo.Positions[(v * 3) + 2] - z);
            if (dx <= 4.5f && dz <= 4.5f) // the neighbouring caps stand at least eight blocks away
            {
                low = Math.Min(low, geo.Positions[(v * 3) + 1]);
                high = Math.Max(high, geo.Positions[(v * 3) + 1]);
                wide = Math.Max(wide, Math.Max(dx, dz));
            }
        }

        Assert.True(low < cap.Land + 1 + offset, $"the stem starts in the ground ({low} against {cap.Land})");
        Assert.Equal(cap.Body.Top + offset, high, 3);
        Assert.InRange(wide, 1.4f, 4.5f);
        Assert.All(geo.Indices, i => Assert.InRange(i, 0, geo.VertexCount - 1));
        Assert.True(geo.MaxY >= high && geo.MinY <= low, "the bounds hold the stem and the cap");
    }

    /// <summary>Many crowns carry a pond in their middle. A crown drawn as one body is a meadow from afar, not a lake up to its rim.</summary>
    [Fact]
    public void ACrownWithAPond_IsAMeadowFromAfar()
    {
        var generator = Generator();
        var planet = Content.GetPlanet("savanna")!;
        var bands = new WorldGenerator.ColumnBand[WorldGenerator.MaxColumnBands];
        int ponds = 0;
        foreach (var cap in Scan(Source("savanna"), 32).SelectMany(c => c.Caps).Where(c => c.Own && !c.Bar))
        {
            int n = generator.GetExtraBands(planet, (cap.West + cap.East) >> 1, (cap.South + cap.North) >> 1, bands);
            ponds += bands.Take(n).Any(b => b.Kind == WorldGenerator.BandKind.IslandPond) ? 1 : 0;
            Assert.Equal(FarSurface.Ground, cap.Body.Surface.Surface);
        }

        Assert.True(ponds > 0, "the savanna should have a crown with a pond in the scanned area");
    }

    /// <summary>The stem of a second storey is drawn at its own width; no slab a cell wide is left where it stands.</summary>
    [Fact]
    public void ASecondStorey_LeavesNoSlabOfItsStem()
    {
        int storeys = 0;
        foreach (var (_, _, _, floats, caps) in Scan(Source("pillar_world"), 8))
        {
            foreach (var cap in caps.Where(c => !c.OnGround))
            {
                storeys++;
                Assert.DoesNotContain(floats, f => f.Kind == FarFloatKind.Solid && f.Bottom < cap.Body.Bottom && f.Top + FarTerrainSource.AttachGap >= cap.Body.Bottom);
            }
        }

        Assert.True(storeys > 0, "the pillar world should have a second storey in the scanned area");
    }

    /// <summary>#3960: a build on a cap of its own size stands on the cap; the land under the cap stays where it is. What stands
    /// out over the patch square is inside the bounds the client gives the mesh.</summary>
    [Fact]
    public void ABuildOnACap_StandsOnTheCap_NotOnAPillarFromTheGround()
    {
        var source = Source("badlands");
        var (x, z, sample, _, caps) = Scan(source, 8).First(c => c.Caps.Count == 1 && c.Floats.Length == 0 && !c.Caps[0].Bar && c.Sample.Top < c.Caps[0].Body.Bottom);
        var cap = caps[0];
        var key = new FarPatchKey(0, FloorDiv(x, 128), FloorDiv(z, 128));
        int tx = FloorDiv(x, 64), tz = FloorDiv(z, 64), roof = cap.Body.Top + 9;
        var overlay = new FarTerrainOverlay();
        overlay.Reset(Circumference);
        overlay.Apply(new FarTerrainTile
        {
            TileX = tx,
            TileZ = tz,
            Version = 1,
            Cells = new[] { (byte)((((z - (tz * 64)) / 4) * FarTerrainTile.CellsPerSide) + ((x - (tx * 64)) / 4)) },
            TopY = new[] { (short)roof },
            Blocks = new ushort[] { 3 },
            Tints = new[] { 0 },
        });

        const uint Built = 0xFF0000FFu;
        var geo = new FarPatchBuilder(key, 1024, source).BuildGeometry(overlay, (s, e, t) => e ? Built : Grey);
        float offset = FarTerrainLayout.HeightOffset(0), size = FarTerrainLayout.PatchSize(0);
        int vertex = ((z - key.OriginZ) / 8 * 17) + ((x - key.OriginX) / 8);
        Assert.Equal(sample.Top + offset, geo.Positions[(vertex * 3) + 1], 3);
        Assert.DoesNotContain(Built, geo.Colors.Take(geo.GridVertexCount));
        var built = Enumerable.Range(geo.GridVertexCount, geo.VertexCount - geo.GridVertexCount).Where(v => geo.Colors[v] == Built).ToList();
        Assert.NotEmpty(built);
        Assert.All(built, v => Assert.Equal(roof + 1 + offset, geo.Positions[(v * 3) + 1], 3));
        Assert.All(built, v => Assert.InRange(geo.Positions[v * 3] + key.OriginX, cap.West, cap.East + 1));
        for (int v = 0; v < geo.TreeVertexStart; v++)
        {
            Assert.InRange(geo.Positions[v * 3], -geo.Overhang, size + geo.Overhang);
            Assert.InRange(geo.Positions[(v * 3) + 2], -geo.Overhang, size + geo.Overhang);
        }
    }

    /// <summary>The same patch comes out the same, whatever the source was asked before.</summary>
    [Fact]
    public void ThePatchIsTheSame_FromAFreshSource()
    {
        var used = Source("badlands");
        foreach (var _ in Scan(used, 32))
        {
        }

        for (int px = 0; px < 6; px++)
        {
            var key = new FarPatchKey(0, px, -1);
            var a = Build(used, key, stepped: true);
            var b = Build(Source("badlands"), key, stepped: true);
            Assert.Equal(b.Positions, a.Positions);
            Assert.Equal(b.Indices, a.Indices);
        }
    }

    private static FarPatchGeometry Build(FarTerrainSource source, FarPatchKey key, bool stepped)
    {
        var overlay = new FarTerrainOverlay();
        overlay.Reset(Circumference);
        return new FarPatchBuilder(key, 1024, source).BuildGeometry(overlay, (s, e, t) => Grey, stepped: stepped);
    }

    private static bool IsCap(WorldGenerator generator, Shared.Definitions.PlanetType planet, int x, int z, FarFloat f)
    {
        var bands = new WorldGenerator.ColumnBand[WorldGenerator.MaxColumnBands];
        int n = generator.GetExtraBands(planet, x, z, bands);
        return bands.Take(n).Any(b => b.Kind == WorldGenerator.BandKind.Cap && b.Bottom == f.Bottom);
    }

    /// <summary>Whether a column lies well inside its patch, so the points of that patch met the cap.</summary>
    private static bool Inside(int v, int size) => v - (FloorDiv(v, size) * size) is var at && at >= 8 && at < size - 8;

    private static int FloorDiv(int a, int b) => (int)Math.Floor((double)a / b);
}
