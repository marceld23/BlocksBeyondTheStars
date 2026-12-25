// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The light a figure looks its place up in, on hand-built scenes: as bright as the ground beside it, dark behind a wall, and
/// with the way to the lamp in every lit cell. The eye is in cell (0, 0, 0), so the box runs from (-32, -24, -32) up.
/// </summary>
public sealed class FigureLightFieldTests
{
    private const int White = 0xFFFFFF;
    private static readonly BlockId Stone = new BlockId(1);
    private static readonly bool[] StoneStops = { false, true };

    /// <summary>A world of air with the blocks and lamps the test sets.</summary>
    private sealed class Scene
    {
        private readonly Dictionary<ChunkCoord, ChunkData> _chunks = new Dictionary<ChunkCoord, ChunkData>();

        public List<(Vector3i Pos, int Rgb)> Lamps { get; } = new List<(Vector3i Pos, int Rgb)>();

        public FigureLightField Field { get; } = new FigureLightField();

        public Scene Lamp(int x, int y, int z, int rgb = White, int reach = BlockLight.DefaultRadius)
        {
            Lamps.Add((new Vector3i(x, y, z), BlockLight.Pack(rgb, reach, surfaceOnly: false)));
            return this;
        }

        public Scene Fill(int x0, int x1, int y0, int y1, int z0, int z1, BlockId id)
        {
            for (int x = x0; x <= x1; x++)
            {
                for (int y = y0; y <= y1; y++)
                {
                    for (int z = z0; z <= z1; z++)
                    {
                        Set(x, y, z, id);
                    }
                }
            }

            return this;
        }

        public void Set(int x, int y, int z, BlockId id)
        {
            const int n = WorldConstants.ChunkSize;
            var at = new ChunkCoord((int)Math.Floor(x / (double)n), (int)Math.Floor(y / (double)n), (int)Math.Floor(z / (double)n));
            if (!_chunks.TryGetValue(at, out var chunk))
            {
                _chunks[at] = chunk = new ChunkData(at);
            }

            chunk.Set(x - (at.X * n), y - (at.Y * n), z - (at.Z * n), id);
        }

        /// <summary>One round as the client runs it: place the box, hand over chunks and lamps, solve, let go.</summary>
        public bool Solve(double now = 0.0, int eyeX = 0)
        {
            Field.Place(eyeX, 0, 0);
            for (int i = 0; i < Field.ChunkCount; i++)
            {
                Field.SetChunk(i, _chunks.TryGetValue(Field.ChunkAt(i), out var chunk) ? chunk : null);
            }

            Field.Sources.AddRange(Lamps);
            bool changed = Field.Solve(StoneStops, Plain, now, skyEvery: 1.0);
            Field.DropChunks();
            return changed;
        }

        /// <summary>The red light of a cell, as the shader reads it back.</summary>
        public float Red(int x, int y, int z)
        {
            float root = Field.Light[Index(x, y, z)] / 255f;
            return root * root * FigureLightField.Peak;
        }

        public byte Open(int x, int y, int z) => Field.Light[Index(x, y, z) + 3];

        public float Sky(int x, int y, int z) => Field.Aim[Index(x, y, z) + 3] / 255f;

        public (float X, float Y, float Z) Aim(int x, int y, int z)
        {
            int i = Index(x, y, z);
            return (Way(Field.Aim[i]), Way(Field.Aim[i + 1]), Way(Field.Aim[i + 2]));
        }

        private static void Plain(ref float r, ref float g, ref float b)
        {
        }

        private static float Way(byte stored) => (stored - 128) / 127f;

        private int Index(int x, int y, int z)
            => ((((z - Field.OriginZ) * FigureLightField.SizeY) + y - Field.OriginY) * FigureLightField.SizeX + x - Field.OriginX) * 4;
    }

    [Fact]
    public void ALamp_LosesOneStepABlock_LikeTheLightOnTheBlocks()
    {
        var scene = new Scene().Lamp(0, 0, 0);
        Assert.True(scene.Solve());

        Assert.Equal(1f, scene.Red(0, 0, 0), 0.01f);
        Assert.Equal(6f / 9f, scene.Red(3, 0, 0), 0.01f);
        Assert.Equal(3f / 9f, scene.Red(3, -2, 1), 0.01f);
        Assert.Equal(0f, scene.Red(9, 0, 0));
    }

    [Fact]
    public void ANaturalLight_StartsLower_AndEndsAfterItsOwnReach()
    {
        var scene = new Scene().Lamp(0, 0, 0, reach: 4);
        scene.Solve();

        Assert.Equal(0.8f, scene.Red(0, 0, 0), 0.01f);
        Assert.Equal(0.6f, scene.Red(1, 0, 0), 0.01f);
        Assert.Equal(0f, scene.Red(4, 0, 0));
    }

    [Fact]
    public void AWall_KeepsTheLightOut_AndCountsForNothingItself()
    {
        var scene = new Scene().Lamp(0, 0, 0).Fill(3, 3, -14, 14, -14, 14, Stone);
        scene.Solve();

        Assert.True(scene.Red(2, 0, 0) > 0.7f);
        Assert.Equal(0, scene.Open(3, 0, 0)); // the shader takes the wall out of the mean by this
        Assert.Equal(255, scene.Open(4, 0, 0));
        Assert.Equal(0f, scene.Red(4, 0, 0));
        Assert.Equal((0f, 0f, 0f), scene.Aim(4, 0, 0));
    }

    [Fact]
    public void ALampInItsOwnCube_Shines_SolidAsItIs()
    {
        var scene = new Scene().Lamp(0, 0, 0).Fill(0, 0, 0, 0, 0, 0, Stone);
        scene.Solve();

        Assert.Equal(255, scene.Open(0, 0, 0));
        Assert.Equal(8f / 9f, scene.Red(0, 1, 0), 0.01f);
    }

    [Fact]
    public void ALitCell_KnowsTheWayToItsLamp()
    {
        var scene = new Scene().Lamp(0, 0, 0);
        scene.Solve();

        var beside = scene.Aim(4, 0, 0);
        Assert.Equal(-1f, beside.X, 0.02f);
        Assert.Equal(0f, beside.Y, 0.02f);
        Assert.Equal(0f, beside.Z, 0.02f);

        var below = scene.Aim(0, -5, 0);
        Assert.Equal(1f, below.Y, 0.02f);
    }

    [Fact]
    public void AroundACorner_TheLightComesThroughTheOpening_NotThroughTheWall()
    {
        // The wall stands at x = 3 and ends at z = 0; the light reaches the cell behind it round that end.
        var scene = new Scene().Lamp(0, 0, 0).Fill(3, 3, -14, 14, -14, 0, Stone);
        scene.Solve();

        Assert.Equal(3f / 9f, scene.Red(4, 0, 0), 0.01f);
        var way = scene.Aim(4, 0, 0);
        Assert.True(way.Z > 0.7f, $"the opening lies toward +z, the way is {way}");
        Assert.True(way.X is < 0f and > -0.6f, $"away from the wall it gets darker, not brighter; the way is {way}");
    }

    [Theory]
    [InlineData(-1)] // on the floor
    [InlineData(1)]  // under the ceiling
    public void BehindABend_FloorAndCeilingDoNotTurnTheWay(int y)
    {
        // Two passages in the rock, three wide and three high, that meet in a right angle; the lamp hangs in the first one.
        var scene = new Scene().Lamp(-3, 0, 0).Fill(-8, 8, -6, 6, -8, 8, Stone)
            .Fill(-6, 1, -1, 1, -1, 1, BlockId.Air).Fill(-1, 1, -1, 1, -1, 7, BlockId.Air);
        scene.Solve();

        Assert.Equal(3f / 9f, scene.Red(-1, y, 3), 0.01f);
        var way = scene.Aim(-1, y, 3);
        Assert.True(way.Z < -0.7f, $"the light comes round the bend at -z, the way is {way}");
        Assert.True(way.X < 0f, $"the lamp hangs toward -x, the way is {way}");
        Assert.True(Math.Abs(way.Y) < 0.5f, $"neither the floor nor the ceiling gives light, the way is {way}");
    }

    [Fact]
    public void ALampOutsideTheBox_ReachesIn()
    {
        var scene = new Scene().Lamp(34, 0, 0); // the box ends at x = 31
        scene.Solve();

        Assert.Equal(6f / 9f, scene.Red(31, 0, 0), 0.01f);
    }

    [Fact]
    public void TheSky_IsOpenAboveTheGround_AndGoneInASealedHole()
    {
        var scene = new Scene().Fill(-15, 15, -20, 0, -15, 15, Stone);
        scene.Set(0, -10, 0, BlockId.Air);
        scene.Solve();

        Assert.Equal(1f, scene.Sky(0, 3, 0), 0.01f);
        Assert.True(scene.Sky(0, -10, 0) < 0.05f);
    }

    [Fact]
    public void ARoom_KeepsAGlimmer_WhereACaveKeepsNone()
    {
        // The ground floor of a house: three storeys over it, each with a ceiling one block thick, and no window in reach.
        var house = new Scene().Fill(-12, 12, 3, 3, -12, 12, Stone).Fill(-12, 12, 7, 7, -12, 12, Stone).Fill(-12, 12, 11, 11, -12, 12, Stone);
        house.Solve();
        Assert.Equal(FigureLightField.RoomSky, house.Sky(0, 0, 0), 0.01f);

        // A wall of the storey above leaves no dark stripe in the room.
        house.Fill(0, 0, 4, 6, -12, 12, Stone);
        house.Solve(now: 5.0);
        Assert.Equal(FigureLightField.RoomSky, house.Sky(0, 0, 0), 0.01f);

        // Rock is thicker than a ceiling, also over a ledge.
        var cave = new Scene().Fill(-12, 12, 8, 7 + SkylightRules.CoverSolid, -12, 12, Stone).Fill(-3, 3, 3, 3, -3, 3, Stone);
        cave.Solve();
        Assert.Equal(0f, cave.Sky(0, 0, 0));

        // The roof of a cavern so high that it lies above the grid is still one.
        var cavern = new Scene().Fill(-12, 12, 40, 44, -12, 12, Stone);
        cavern.Solve();
        Assert.Equal(0f, cavern.Sky(0, 0, 0));
    }

    [Fact]
    public void NothingChanged_NothingToUpload()
    {
        var scene = new Scene().Lamp(0, 0, 0).Fill(-4, 4, -3, -3, -4, 4, Stone);
        Assert.True(scene.Solve(now: 0.0));
        Assert.False(scene.Solve(now: 5.0));

        scene.Lamps[0] = (scene.Lamps[0].Pos, BlockLight.Pack(0xFF0000, BlockLight.DefaultRadius, surfaceOnly: false));
        Assert.True(scene.Solve(now: 5.1));
        Assert.False(scene.Solve(now: 5.2));
    }

    [Fact]
    public void AnEdit_ShowsAtOnce_AndItsSkylightWithinItsTime()
    {
        var scene = new Scene().Lamp(0, 0, 0);
        scene.Solve(now: 0.0);

        scene.Fill(2, 2, -14, 14, -14, 14, Stone);
        Assert.True(scene.Solve(now: 0.2));
        Assert.Equal(0f, scene.Red(4, 0, 0));
        Assert.False(scene.Solve(now: 0.4)); // the skylight still waits
        Assert.True(scene.Solve(now: 1.5));
        Assert.False(scene.Solve(now: 9.0));
    }

    [Fact]
    public void TheBox_MovesInSteps_AndKeepsTheEyeInItsMiddle()
    {
        Assert.Equal(-32, FigureLightField.OriginFor(0, 64));
        Assert.Equal(-32, FigureLightField.OriginFor(3, 64));
        Assert.Equal(-32, FigureLightField.OriginFor(-4, 64));
        Assert.Equal(-24, FigureLightField.OriginFor(4, 64));
        Assert.Equal(-40, FigureLightField.OriginFor(-5, 64));

        var scene = new Scene().Lamp(0, 0, 0);
        scene.Solve(now: 0.0);
        Assert.False(scene.Solve(now: 0.1, eyeX: 3));
        Assert.True(scene.Solve(now: 0.2, eyeX: 9));
        Assert.Equal(6f / 9f, scene.Red(3, 0, 0), 0.01f); // the lamp stays where it is
    }

    [Fact]
    public void EveryChunkTheLightCanComeFrom_IsAskedFor()
    {
        foreach (int eye in new[] { 0, 7, -5, 100, -333 })
        {
            var field = new FigureLightField();
            field.Place(eye, eye, eye);
            var asked = Enumerable.Range(0, field.ChunkCount).Select(field.ChunkAt).ToHashSet();
            Assert.Equal(field.ChunkCount, asked.Count);
            for (int corner = 0; corner < 8; corner++)
            {
                var at = new ChunkCoord(
                    Chunk((corner & 1) == 0 ? field.OriginX - FigureLightField.Margin : field.OriginX + FigureLightField.SizeX + FigureLightField.Margin - 1),
                    Chunk((corner & 2) == 0 ? field.OriginY - FigureLightField.Margin : field.OriginY + FigureLightField.SizeY + FigureLightField.Margin - 1),
                    Chunk((corner & 4) == 0 ? field.OriginZ - FigureLightField.Margin : field.OriginZ + FigureLightField.SizeZ + FigureLightField.Margin - 1));
                Assert.Contains(at, asked);
                Assert.True(field.Lights(at));
            }
        }

        static int Chunk(int cell) => (int)Math.Floor(cell / (double)WorldConstants.ChunkSize);
    }
}
