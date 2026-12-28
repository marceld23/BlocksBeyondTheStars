// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4707 (a dense bed of water plants) and #4708 (a stair, a fence, a lamp in the pond) on real content: the mesher's water rules
/// (<see cref="WaterCells"/>) and the client's <see cref="WaterProbe"/> give the same answers, on both sides of a chunk border,
/// and an edit near a bed re-meshes as far as the bed can carry the change.
/// </summary>
public sealed class WaterBedAndFormTests
{
    private const int N = WorldConstants.ChunkSize;
    private const int Y = 4; // the water level of every pond here
    private static readonly GameContent Content = TestContent.Shared;

    private static BlockId Id(string key) => Content.GetBlock(key)!.NumericId;

    /// <summary>Two chunks side by side along x, filled cell by cell and stored in a real <see cref="ClientWorld"/>.</summary>
    private sealed class Scene
    {
        private readonly ushort[][] _blocks = { new ushort[N * N * N], new ushort[N * N * N] };
        private readonly Dictionary<int, int>[] _shapes = { new(), new() };

        public void Set(int x, int y, int z, string key, BlockShape shape = 0)
        {
            int at = (((y * N) + z) * N) + (x % N);
            _blocks[x / N][at] = key == "air" ? (ushort)0 : Id(key).Value;
            if (shape != 0)
            {
                _shapes[x / N][at] = ShapeCode.Pack(shape, 0);
            }
        }

        public void Fill(int x0, int x1, int y, int z0, int z1, string key)
        {
            for (int x = x0; x <= x1; x++)
                for (int z = z0; z <= z1; z++)
                {
                    Set(x, y, z, key);
                }
        }

        /// <summary>A pond one cell deep in a stone floor.</summary>
        public static Scene Pond(int x0, int x1, int z0, int z1)
        {
            var s = new Scene();
            for (int y = 0; y <= Y; y++)
            {
                s.Fill(0, (2 * N) - 1, y, 0, N - 1, "stone");
            }

            s.Fill(x0, x1, Y, z0, z1, "water");
            return s;
        }

        public ClientWorld World(bool second = true)
        {
            var world = new ClientWorld();
            for (int c = 0; c < (second ? 2 : 1); c++)
            {
                var index = new List<int>(_shapes[c].Keys);
                world.StoreChunk(new ChunkCoord(c, 0, 0), _blocks[c], shapeIndex: index.ToArray(),
                    shapeData: index.ConvertAll(i => _shapes[c][i]).ToArray());
            }

            return world;
        }
    }

    /// <summary>The water rules as the mesher starts them (ChunkMesher.BuildContext.cs): plants and slim props, forms, lamps.</summary>
    private static WaterCells Cells(ClientWorld world)
    {
        string KeyOf(BlockId id) => Content.BlockById(id)?.Key ?? string.Empty;
        bool Prop(BlockId id) => FloraCatalog.IsPlantKey(KeyOf(id)) || KeyOf(id) is "torch" or "torch_off" or "lantern" or "lantern_off" or "ladder";
        var cells = new WaterCells();
        cells.Begin(world.GetBlock, (x, y, z) => world.TryGetBlock(x, y, z, out _), Prop, Prop, Id("water"),
            (x, y, z) => world.GetBlock(x, y, z) is { IsAir: false } id && Content.BlockById(id)?.Category != "door"
                && (WetCell.IsNonFullKey(KeyOf(id)) || !ShapeCode.IsCube(world.GetShape(x, y, z))),
            WetCell.WaterPlantTest(Content));
        return cells;
    }

    [Theory]
    [InlineData("flora_coral")]
    [InlineData("flora_fingercoral")]
    [InlineData("flora_seagrass")]
    [InlineData("flora_lily")]
    [InlineData("flora_kelp")]
    public void TheInnerPlantOfABed_IsWet_ForTheMesherAndTheProbe(string plant)
    {
        var scene = Scene.Pond(2, 10, 2, 10);
        scene.Fill(5, 7, Y, 5, 7, plant);
        var world = scene.World();
        var cells = Cells(world);
        var probe = new WaterProbe(world, Content);
        for (int x = 5; x <= 7; x++)
            for (int z = 5; z <= 7; z++)
            {
                Assert.True(cells.WetProp(x, Y, z));
                Assert.True(cells.WaterContinues(x, Y, z)); // no water face between two cells of the bed
                Assert.False(cells.OpenForWater(x, Y, z));
                Assert.True(cells.OpenForWater(x, Y + 1, z)); // the closed top looks into the air
                Assert.True(probe.IsWet(x, Y, z));
                Assert.False(probe.IsWet(x, Y + 1, z));
            }
    }

    [Fact]
    public void AnOrdinaryPlant_InTheMiddleOfABed_KeepsTodaysRule()
    {
        var scene = Scene.Pond(2, 10, 2, 10);
        scene.Fill(5, 7, Y, 5, 7, "flora_fern");
        var world = scene.World();
        Assert.False(Cells(world).WetProp(6, Y, 6));
        Assert.False(new WaterProbe(world, Content).IsWet(6, Y, 6));
    }

    [Fact]
    public void ABedAcrossAChunkBorder_GivesTheSameAnswer_WhicheverSideAsksFirst()
    {
        var scene = Scene.Pond(N - 6, N + 5, 2, 12);
        scene.Fill(N - 4, N + 3, Y, 4, 10, "flora_seagrass");
        var world = scene.World();
        var west = Cells(world);
        var east = Cells(world);
        var probe = new WaterProbe(world, Content);
        for (int z = 4; z <= 10; z++)
        {
            for (int x = N - 4; x <= N + 3; x++)
            {
                Assert.True(west.WetProp(x, Y, z));
                Assert.True(east.WetProp((2 * N) - 1 - x, Y, 14 - z)); // the same cells the other way round
                Assert.True(probe.IsWet(x, Y, z));
            }
        }
    }

    [Fact]
    public void ABedWhoseWaterIsInAMissingChunk_ShowsNoDryBox()
    {
        var scene = Scene.Pond(N - 4, N + 4, 6, 6); // a ditch into the second chunk
        scene.Fill(N - 4, N + 1, Y, 6, 6, "flora_coral");
        var half = scene.World(second: false);
        Assert.True(Cells(half).WetProp(N - 2, Y, 6));
        Assert.True(new WaterProbe(half, Content).IsWet(N - 2, Y, 6));
        Assert.True(Cells(scene.World()).WetProp(N - 2, Y, 6)); // and the answer stands once the chunk is here
    }

    [Theory]
    [InlineData("stone", BlockShape.Stairs)]
    [InlineData("stone", BlockShape.Fence)]
    [InlineData("table_lamp", (BlockShape)0)]
    [InlineData("light_switch", (BlockShape)0)]
    public void AFormInThePond_IsWet_AtTheSurfaceAndUnderWater(string key, BlockShape shape)
    {
        var scene = Scene.Pond(2, 10, 2, 10);
        scene.Fill(2, 10, Y - 1, 2, 10, "water"); // two deep
        scene.Set(6, Y, 6, key, shape);
        scene.Set(4, Y - 1, 4, key, shape);
        var world = scene.World();
        var cells = Cells(world);
        var probe = new WaterProbe(world, Content);
        Assert.True(cells.WetForm(6, Y, 6));
        Assert.True(cells.WaterContinues(6, Y, 6));
        Assert.False(cells.WetProp(6, Y, 6)); // no plant: it takes no aquatic sway
        Assert.True(cells.WetForm(4, Y - 1, 4));
        Assert.True(probe.IsWet(6, Y, 6));
        Assert.True(probe.IsWet(4, Y - 1, 4));
    }

    [Fact]
    public void AStairOnTheBank_OrInADryRoomBesideThePond_StaysDry()
    {
        var scene = Scene.Pond(2, 8, 2, 8);
        scene.Set(9, Y, 5, "stone", BlockShape.Stairs); // let into the bank: one water side
        scene.Set(9, Y + 1, 7, "stone", BlockShape.Stairs); // on it
        scene.Fill(11, 13, Y, 4, 6, "air"); // a room behind a wall, on the level of the water
        scene.Set(12, Y, 5, "stone", BlockShape.Stairs);
        var world = scene.World();
        var cells = Cells(world);
        var probe = new WaterProbe(world, Content);
        foreach (var (x, y, z) in new[] { (9, Y, 5), (9, Y + 1, 7), (12, Y, 5) })
        {
            Assert.False(cells.WetForm(x, y, z));
            Assert.False(cells.WaterContinues(x, y, z)); // the water beside it keeps its closing face
            Assert.False(probe.IsWet(x, y, z));
        }
    }

    [Theory]
    [InlineData("stone", (BlockShape)0)]
    [InlineData("crate", (BlockShape)0)]
    [InlineData("workbench", (BlockShape)0)]
    [InlineData("trapdoor", BlockShape.Panel)]
    public void AFullBlockAMachineAndATrapdoor_TakeNoWaterIn(string key, BlockShape shape)
    {
        var scene = Scene.Pond(2, 10, 2, 10);
        scene.Set(6, Y, 6, key, shape);
        Assert.False(Cells(scene.World()).WetForm(6, Y, 6));
        Assert.False(Cells(scene.World()).WaterContinues(6, Y, 6));
    }

    /// <summary>Every device drawn from a form that is no non-full block of the shared rule seals a room, so it takes no water in;
    /// the ones that do not seal are the lamps and the light switch, and those are on the list.</summary>
    [Fact]
    public void AFormedDevice_EitherSeals_OrIsANonFullBlock()
    {
        foreach (var block in Content.Blocks.Values)
        {
            if (DeviceForms.TryGet(block.Key, out _))
            {
                Assert.True(block.Airtight != WetCell.IsNonFullKey(block.Key), block.Key);
            }
        }
    }

    [Fact]
    public void AnEdit_ReachesTheWaterOfOtherChunks_WhenItIsWater_OrTouchesABed()
    {
        var scene = Scene.Pond(2, 10, 2, 10);
        scene.Fill(5, 7, Y, 5, 7, "flora_coral");
        var probe = new WaterProbe(scene.World(), Content);
        ushort water = Id("water").Value, stone = Id("stone").Value, coral = Id("flora_coral").Value, fern = Id("flora_fern").Value;

        Assert.True(probe.EditReachesWater(water, 0, 20, Y, 5));
        Assert.True(probe.EditReachesWater(0, water, 20, Y, 5));
        Assert.True(probe.EditReachesWater(coral, 0, 20, Y, 5)); // the plant itself, set or taken
        Assert.True(probe.EditReachesWater(stone, coral, 20, Y, 5));
        Assert.True(probe.EditReachesWater(0, stone, 8, Y, 6)); // a stone on each of the bed's four sides
        Assert.True(probe.EditReachesWater(0, stone, 4, Y, 6));
        Assert.True(probe.EditReachesWater(0, stone, 6, Y, 8));
        Assert.True(probe.EditReachesWater(0, stone, 6, Y, 4));
        Assert.False(probe.EditReachesWater(0, stone, 9, Y, 6)); // two cells off
        Assert.False(probe.EditReachesWater(0, stone, 6, Y + 1, 6)); // above it: no side
        Assert.False(probe.EditReachesWater(fern, stone, 20, Y, 5)); // an ordinary edit costs no wide re-mesh
        Assert.False(WaterSurface.EditReachesWater((_, _, _) => coral, _ => true, 0, coral, coral, 0, 0, 0)); // no water block, no water
    }

    /// <summary>#4728: a lake three deep that is open at the side, right at a chunk border, with sea grass in the middle layer and a
    /// lily on top: every layer has an open side, and none of them runs down like a fall.</summary>
    [Theory]
    [InlineData(N - 1)] // the open side looks into the second chunk
    [InlineData(N + 1)] // the lake behind it lies in the first one
    public void TheOpenSideOfALake_Stands_AcrossAChunkBorder(int edge)
    {
        var scene = Scene.Pond(edge - 9, edge, 2, 12);
        scene.Fill(edge - 9, edge, Y - 1, 2, 12, "water");
        scene.Fill(edge - 9, edge, Y - 2, 2, 12, "water");
        scene.Set(edge, Y - 1, 6, "flora_seagrass");
        scene.Set(edge, Y, 9, "flora_lily");
        for (int y = Y - 2; y <= Y; y++)
        {
            scene.Fill(edge + 1, edge + 3, y, 2, 12, "air");
        }

        var world = scene.World();
        var cells = Cells(world);
        for (int z = 2; z <= 12; z++)
            for (int y = Y - 2; y <= Y; y++)
            {
                Assert.True(cells.WaterContinues(edge, y, z));
                Assert.True(cells.OpenForWater(edge + 1, y, z));
                Assert.False(cells.RunsFree(edge, y, z));
            }

        Assert.True(WaterfallDetect.IsFalling(world.GetBlock, Id("water"), edge, Y - 2, 4)); // by its shape alone it would
        if (edge < N)
        {
            Assert.False(Cells(scene.World(second: false)).OpenForWater(edge + 1, Y - 1, 6)); // no side toward a missing chunk
        }
    }

    /// <summary>#4728: a curtain of water down a wall with a kelp in it, once in the middle and once at its foot.</summary>
    [Fact]
    public void APlantInAFall_HangsInIt_AndOneInALakeDoesNot()
    {
        var scene = Scene.Pond(2, 10, 2, 10);
        for (int y = Y + 1; y <= Y + 7; y++)
        {
            scene.Fill(2, 10, y, 11, 11, "stone");
            scene.Fill(3, 9, y, 10, 10, "water");
        }

        scene.Set(6, Y + 4, 10, "flora_kelp");
        scene.Set(4, Y + 1, 10, "flora_kelp");
        var cells = Cells(scene.World());
        Assert.True(cells.RunsFree(5, Y + 4, 10));
        Assert.True(cells.WetProp(6, Y + 4, 10));
        for (int y = Y + 1; y <= Y + 6; y++)
        {
            Assert.True(cells.RunsFree(6, y, 10), $"y {y}"); // the plant and the water above and below it
            Assert.True(cells.RunsFree(4, y, 10), $"y {y}");
        }

        Assert.False(cells.RunsFree(6, Y, 6));
    }

    /// <summary>#4728: an open side eleven cells high runs over its whole length, also where kelp stands in it.</summary>
    [Fact]
    public void KelpInAHighOpenSide_DoesNotCutTheFallIntoStrips()
    {
        var scene = Scene.Pond(2, 10, 2, 12);
        for (int y = Y; y <= N - 1; y++)
        {
            scene.Fill(2, 10, y, 2, 12, "water");
        }

        scene.Set(10, Y + 5, 7, "flora_kelp");
        for (int y = Y + 4; y <= Y + 6; y++)
        {
            scene.Set(10, y, 4, "flora_kelp");
        }

        var cells = Cells(scene.World());
        for (int z = 2; z <= 12; z++)
            for (int y = Y + 1; y < N - 1; y++)
            {
                Assert.True(cells.RunsFree(10, y, z), $"y {y}, z {z}");
            }
    }

    /// <summary>#4728: the spray and the sound ask by the rule of the picture. A calm lake side with plants behind it is no fall.</summary>
    [Theory]
    [InlineData("water")]
    [InlineData("flora_seagrass")]
    [InlineData("flora_kelp")]
    public void SprayAndSound_FollowThePicture(string behind)
    {
        var scene = Scene.Pond(2, 11, 2, 12); // the lake's side is open at x = 10, a pool lies at its foot
        for (int y = Y + 1; y <= Y + 6; y++)
        {
            scene.Fill(2, 10, y, 2, 12, "water");
        }

        for (int y = Y; y <= Y + 5; y++)
        {
            scene.Fill(8, 8, y, 2, 12, behind);
        }

        var world = scene.World();
        var cells = Cells(world);
        var probe = new WaterProbe(world, Content);
        for (int z = 3; z <= 11; z++)
        {
            for (int y = Y + 1; y <= Y + 5; y++)
            {
                Assert.False(cells.RunsFree(10, y, z), $"y {y}, z {z}");
                Assert.False(probe.RunsFree(10, y, z), $"y {y}, z {z}");
            }

            Assert.Equal(0, probe.FreeDrop(10, Y, z, 24));
        }

        scene.Fill(2, 9, Y + 1, 2, 12, "stone"); // the same side as a sheet down a rock
        for (int y = Y + 2; y <= Y + 6; y++)
        {
            scene.Fill(2, 9, y, 2, 12, "stone");
        }

        probe = new WaterProbe(scene.World(), Content);
        Assert.True(probe.RunsFree(10, Y + 1, 5));
        Assert.Equal(5, probe.FreeDrop(10, Y, 5, 24));
    }

    /// <summary>#4728: a machine or a trapdoor on the bed of a lake: water stands around it although it takes none in.</summary>
    [Theory]
    [InlineData("workbench", (BlockShape)0)]
    [InlineData("trapdoor", BlockShape.Panel)]
    public void WaterStandsAround_AMachineOnTheBed_NotOneInTheBank(string key, BlockShape shape)
    {
        var scene = Scene.Pond(2, 10, 2, 10);
        scene.Set(6, Y, 6, key, shape);
        scene.Set(11, Y, 6, key, shape);
        var cells = Cells(scene.World());
        Assert.True(cells.WaterStandsAround(6, Y, 6));
        Assert.False(cells.WaterStandsAround(11, Y, 6));
    }

    [Fact]
    public void TheWalkThroughABed_StaysInsideTheReachAnEditReMeshes()
        // The edit is one step beside the bed, and the mesher reads one cell further to hide or draw a face.
        => Assert.True(WetCell.MaxBedSteps + 2 <= WaterSurface.MeshReach);
}
