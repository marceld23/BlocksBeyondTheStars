// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests.AirFlight;

/// <summary>#4799: the three kinds of ground on the planet map, and the loaded land that is drawn sharp.</summary>
public sealed class MapGroundTests
{
    private const int Circ = 6000;
    private const int Cell = ExploredMap.CellChunks * WorldConstants.ChunkSize;

    private static int CellAt(int x, int z) => ExploredMap.CellIndex(
        WorldConstants.CanonicalChunkX((int)MathF.Floor(x / 16f), Circ), WorldConstants.CanonicalChunkZ((int)MathF.Floor(z / 16f), Circ), Circ);

    private static byte[] Map(params int[] cells)
    {
        var (cols, rows) = ExploredMap.GridFor(Circ);
        var map = new byte[ExploredMap.ByteSize(cols, rows)];
        foreach (int cell in cells)
        {
            ExploredMap.SetBit(map, cell);
        }

        return map;
    }

    [Fact]
    public void HavingBeenThere_CountsMoreThanHavingSeenIt()
    {
        var ground = new MapGround(Circ);
        ground.Set(Map(CellAt(10, 10)), new[] { CellAt(300, 10), 999999, -1 }, Map(CellAt(10, 10), CellAt(300, 10), CellAt(600, 10)));
        Assert.Equal(MapGroundKind.Walked, ground.AtBlock(10, 10));
        Assert.Equal(MapGroundKind.Walked, ground.AtBlock(300 + Circ, 10)); // the scene runs on around the planet
        Assert.Equal(MapGroundKind.SeenFromAir, ground.AtBlock(600, 10));
        Assert.Equal(MapGroundKind.Unknown, ground.AtBlock(900, 10));
        ground.Set(null, null, null);
        Assert.Equal(MapGroundKind.Unknown, ground.AtBlock(10, 10));
    }

    /// <summary>Every spot of the window reads the same through the rectangles as through the cells: no gap, no overlap.</summary>
    [Theory]
    [InlineData(3000f, 200f, 700f)]
    [InlineData(20f, 1470f, 900f)]    // over both seams, with the narrow last column
    [InlineData(5990f, -1480f, 2900f)]
    [InlineData(1234f, 0f, 6000f)]    // the whole planet
    public void TheRectangles_CoverTheWindowExactly(float x, float z, float across)
    {
        var ground = Patchwork();
        var view = new PlanetMapViewport(Circ);
        view.Show(x, z, across);
        var cover = new List<MapGroundRect>();
        ground.Cover(view, cover);
        for (int i = 0; i < 53; i++)
        {
            for (int k = 0; k < 53; k++)
            {
                float u = (i + 0.37f) / 53f, v = 0.5f + ((((k + 0.41f) / 53f) - 0.5f) * view.HeightShare);
                view.ToWorld(u, v, out float wx, out float wz);
                var hits = cover.FindAll(r => u >= r.U0 && u < r.U1 && v >= r.V0 && v < r.V1);
                var kind = ground.AtBlock((int)MathF.Floor(wx), (int)MathF.Floor(wz));
                Assert.Equal(kind == MapGroundKind.Walked ? 0 : 1, hits.Count);
                Assert.All(hits, r => Assert.Equal(kind, r.Kind));
            }
        }

        Assert.All(cover, r => Assert.InRange(r.V1, r.V0, 0.5f + (view.HeightShare / 2f) + 0.0001f));
    }

    [Fact]
    public void NeighboursInARow_AreOneRectangle_AndAWalkedCellHasFourLines()
    {
        var ground = new MapGround(Circ);
        var view = new PlanetMapViewport(Circ);
        view.Show(1500f, 100f, 1000f);
        var list = new List<MapGroundRect>();
        ground.Cover(view, list);
        Assert.InRange(list.Count, 1, (1000 / Cell) + 2); // one a row
        ground.Borders(view, list);
        Assert.Empty(list);

        ground.Set(Map(CellAt(1500, 100)), null, null);
        ground.Borders(view, list);
        Assert.Equal(4, list.Count);
    }

    /// <summary>A mesh of the user interface has room for 65,000 corners; the largest planet must stay below that.</summary>
    [Fact]
    public void TheLargestPlanet_StaysWithinOneMesh()
    {
        const int largest = 16000;
        var (cols, rows) = ExploredMap.GridFor(largest);
        var walked = new List<int>();
        for (int i = 0; i < cols * rows; i++)
        {
            if (((i % cols) + (i / cols)) % 2 == 0)
            {
                walked.Add(i);
            }
        }

        var ground = new MapGround(largest);
        ground.Set(null, walked, null);
        var view = new PlanetMapViewport(largest);
        view.WholePlanet();
        var cover = new List<MapGroundRect>();
        var borders = new List<MapGroundRect>();
        ground.Cover(view, cover);
        ground.Borders(view, borders);
        Assert.True((cover.Count + borders.Count) * 4 < 65000, $"{cover.Count} + {borders.Count}");
    }

    [Fact]
    public void WhatWasSeenFromTheAir_ArrivesWhole_ThenBitByBit()
    {
        var (cols, rows) = ExploredMap.GridFor(Circ);
        var knowledge = new KnowledgeClientState();
        knowledge.OnSeenFromAir(new SeenFromAirData { BodyId = "p", Cols = cols, Rows = rows, Cells = Map(3) });
        int version = knowledge.GroundVersion;
        knowledge.OnSeenFromAir(new SeenFromAirData { BodyId = "p", Cols = cols, Rows = rows, Added = new[] { 5, 70000, -2 } });
        Assert.True(knowledge.GroundVersion > version);
        var map = knowledge.SeenFromAir["p"];
        Assert.True(ExploredMap.GetBit(map, 3) && ExploredMap.GetBit(map, 5));
        Assert.False(ExploredMap.GetBit(map, 4));

        knowledge.OnSeenFromAir(new SeenFromAirData { BodyId = "q", Cols = cols, Rows = rows, Added = new[] { 7 } }); // the first word about a body
        Assert.True(ExploredMap.GetBit(knowledge.SeenFromAir["q"], 7));
        knowledge.OnSeenFromAir(new SeenFromAirData { BodyId = "p", Cols = cols, Rows = rows }); // whole, and nothing seen
        Assert.False(ExploredMap.GetBit(knowledge.SeenFromAir["p"], 3));

        knowledge.OnSeenFromAir(new SeenFromAirData { BodyId = string.Empty, Cols = cols, Rows = rows });
        knowledge.OnSeenFromAir(new SeenFromAirData { BodyId = "r", Cols = 100000, Rows = 100000, Added = new[] { 1 } });
        Assert.Equal(2, knowledge.SeenFromAir.Count);
    }

    [Fact]
    public void TheLoadedLand_LiesOnItsPlace_AcrossTheSeam_AndOnlyWhereOneMayLook()
    {
        var world = new ClientWorld();
        world.SetCircumference(Circ);
        int west = (Circ / 16) - 1; // the last column before X 0
        world.StoreChunk(new ChunkCoord(0, 1, 0), Floor(4, 7));
        world.StoreChunk(new ChunkCoord(0, 0, 0), Floor(9, 9));  // below the first: hidden
        world.StoreChunk(new ChunkCoord(west, 0, 0), Floor(2, 5));
        world.StoreChunk(new ChunkCoord(1, 0, 0), Floor(2, 6));

        var picture = new LoadedGroundPicture();
        picture.Begin(world, Circ, 5f, 5f, (x, _) => x != 16);
        Assert.True(picture.Busy);
        int turns = 0;
        while (!picture.Work(world, id => id << 16, 0.0))
        {
            Assert.True(++turns < 10000);
        }

        Assert.True(turns > 2, "worked out in pieces");
        Assert.False(picture.Busy);
        Assert.Equal(1, picture.Step);
        Assert.Equal((byte)(7 * 1.1f), Red(picture, 3, 3));    // the higher block of the column, at full light
        Assert.Equal((byte)(5 * 0.55f), Red(picture, -3, 3));  // the lowest one, across the seam
        Assert.Equal(0, Alpha(picture, 20, 3));                // may not be shown
        Assert.Equal(0, Alpha(picture, 3, 20));                // not loaded
    }

    [Fact]
    public void AWideView_GetsNoWiderPicture()
    {
        var world = new ClientWorld();
        world.SetCircumference(Circ);
        world.StoreChunk(new ChunkCoord(30, 0, 0), Floor(1, 1));
        world.StoreChunk(new ChunkCoord(80, 0, 0), Floor(1, 1)); // too far
        var picture = new LoadedGroundPicture();
        picture.Begin(world, Circ, 0f, 0f, null);
        Assert.True(picture.Step > 1);
        Assert.InRange(picture.Size, 256, LoadedGroundPicture.MaxPixels);
        while (!picture.Work(world, id => 0xFFFFFF, 5.0))
        {
        }

        Assert.Equal(255, picture.Rgba[Index(picture, 485, 5) + 3]);
    }

    private static int Index(LoadedGroundPicture p, int x, int z)
        => (((((z - p.CentreZ + (p.Side / 2)) / p.Step) * p.Size) + ((x - p.CentreX + (p.Side / 2)) / p.Step)) * 4);

    private static byte Red(LoadedGroundPicture p, int x, int z) => p.Rgba[Index(p, x, z)];

    private static byte Alpha(LoadedGroundPicture p, int x, int z) => p.Rgba[Index(p, x, z) + 3];

    private static ushort[] Floor(int y, ushort block)
    {
        var blocks = new ushort[WorldConstants.BlocksPerChunk];
        for (int x = 0; x < WorldConstants.ChunkSize; x++)
        {
            for (int z = 0; z < WorldConstants.ChunkSize; z++)
            {
                blocks[WorldConstants.LocalIndex(x, y, z)] = block;
            }
        }

        return blocks;
    }

    private static MapGround Patchwork()
    {
        var walked = new List<int>();
        var seen = new List<int>();
        var (cols, rows) = ExploredMap.GridFor(Circ);
        for (int i = 0; i < cols * rows; i++)
        {
            int n = (i * 7919) % 11;
            if (n < 3)
            {
                walked.Add(i);
            }
            else if (n < 7)
            {
                seen.Add(i);
            }
        }

        var ground = new MapGround(Circ);
        ground.Set(Map(walked.ToArray()), null, Map(seen.ToArray()));
        return ground;
    }
}
