// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Numerics;
using BlocksBeyondTheStars.Client.Film;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>The film's looking glass (<see cref="FilmFraming"/>) on a set of 4 x 4 chunks whose picture is known by heart: a floor up to
/// y 4, a wall across it at z 40 to y 12, and sea in the west half.</summary>
public sealed class FilmFramingTests
{
    private static readonly Lazy<GameContent> Content = new(() => TestContent.Shared);
    private static readonly Lazy<FilmSetBlocks> Blocks = new(() => new FilmSetBlocks(Stage(), Content.Value));

    private static FilmFrame Camera(float x, float y, float z, float yaw, float pitch, float lens = 60f)
        => new(new Vector3(x, y, z), FilmLens.Way(yaw, pitch), lens, null, Vector3.UnitZ, 0f);

    [Fact]
    public void Shares_AreThePicture()
    {
        var seen = new FilmFraming(Blocks.Value).Look(Camera(48f, 6.5f, 8f, 0f, 0f), 16f / 9f);
        Assert.Equal(1f, seen.Sky + seen.Sea + seen.Land + seen.Leaves + seen.Plants + seen.Town, 3);
        Assert.InRange(seen.Sky, 0.3f, 0.6f);
        Assert.Equal(FilmCellKind.Air, seen.Inside);

        // The lowest row looks 30 degrees down from 1.5 blocks above the floor.
        Assert.InRange(seen.Nearest, 2.8f, 3.4f);
        Assert.Equal(FilmCellKind.Ground, seen.NearestKind);
    }

    [Fact]
    public void Left_IsLeft()
    {
        var framing = new FilmFraming(Blocks.Value);
        var seen = framing.Look(Camera(32f, 9f, 8f, 0f, -20f), 16f / 9f, columns: 40);
        int row = (seen.Hits.Count / seen.Columns) - 1;
        Assert.Equal(FilmCellKind.Water, seen.Hits[row * 40].Kind);
        Assert.Equal(FilmCellKind.Ground, seen.Hits[(row * 40) + 39].Kind);
        Assert.InRange(seen.Sea, 0.1f, 0.6f);
    }

    [Fact]
    public void ACameraInABlock_IsToldSo() => Assert.Equal(FilmCellKind.Ground, new FilmFraming(Blocks.Value).Look(Camera(48f, 2f, 8f, 0f, 0f)).Inside);

    [Fact]
    public void TheEdge_IsSeen_WhereTheSetEnds()
    {
        var framing = new FilmFraming(Blocks.Value, (_, _) => 3);
        var out_ = framing.Look(Camera(48f, 6.5f, 8f, 180f, -10f));
        Assert.True(out_.EdgeSeen(30f), out_.ToString());
        Assert.True(out_.FarShare > 0.1f, out_.ToString());
        Assert.False(framing.Look(Camera(48f, 6.5f, 8f, 0f, -30f, 20f)).EdgeSeen(30f));
    }

    [Fact]
    public void Between_FindsWhatStandsInTheWay()
    {
        var framing = new FilmFraming(Blocks.Value);
        Assert.Equal(FilmCellKind.Ground, framing.Between(new Vector3(48f, 8f, 8f), new Vector3(48f, 8f, 60f)).Kind);
        Assert.Equal(32f, framing.Between(new Vector3(48f, 8f, 8f), new Vector3(48f, 8f, 60f)).Distance, 3);
        Assert.Equal(FilmCellKind.Air, framing.Between(new Vector3(48f, 8f, 8f), new Vector3(48f, 8f, 39f)).Kind);
    }

    private static FilmSet Stage()
    {
        var chunks = new List<FilmChunk>();
        for (int cx = 0; cx < 4; cx++)
        {
            for (int cz = 0; cz < 4; cz++)
            {
                var cells = new ushort[WorldConstants.BlocksPerChunk];
                for (int i = 0; i < 4096; i++)
                {
                    int x = i & 15, y = (i >> 4) & 15, z = i >> 8, wx = (cx * 16) + x, wz = (cz * 16) + z;
                    int top = wz == 40 ? 12 : wx < 32 ? 2 : 4;
                    cells[WorldConstants.LocalIndex(x, y, z)] = (ushort)(y <= top ? 1 : y <= 4 ? 2 : 0);
                }

                chunks.Add(new FilmChunk(new ChunkCoord(cx, 0, cz), FilmChunkUse.Full, cells, new SortedDictionary<int, FilmCellLook>()));
            }
        }

        return new FilmSet(new FilmWorld { Circumference = 6080, SeaLevel = 4 }, new[] { string.Empty, "stone", "water" }, chunks, Array.Empty<FilmTownCell>());
    }
}
