// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The generator hangs a tree's fruit in the tree's colour, as a dye on the cell (#2038). A plain block a player put where
/// such a fruit hung was plain while he played and wore the fruit's colour after the chunk was loaded again: the load took a
/// stored zero for "nothing to write". It has to clear the cell under the edit, as placing the block did.
/// </summary>
public sealed class PlainBlockOverColouredCellTests : IDisposable
{
    private const string Body = "coloured-cell:test";
    private const int Circumference = 5472;
    private const int FruitTint = 0xC83020;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_plaincell_" + Guid.NewGuid().ToString("N"));
    private readonly GameContent _content = TestContent.Shared;

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private MemoryWorldRepository Repo(string name) => new MemoryWorldRepository(new SaveGamePaths(_root, name));

    /// <summary>The world as a server start makes it: nothing loaded, the edits in <paramref name="repo"/>.</summary>
    private ServerWorld Fresh(IWorldRepository repo, long seed)
    {
        var generator = new WorldGenerator(seed, _content);
        generator.SetTerrainGeneration(WorldDescription.FruitTreesGeneration);
        return new ServerWorld(_content, generator, repo, _content.GetPlanet("jungle")!, Body, Circumference);
    }

    /// <summary>A chunk of air as the generator could hand it over: two coloured fruit and a formed, glowing block.</summary>
    private ChunkData Generated(ChunkCoord coord)
    {
        var fruit = _content.GetBlock("flora_fruit_round")!.NumericId;
        var chunk = new ChunkData(coord);
        foreach (int x in new[] { 3, 5 })
        {
            chunk.Set(x, 6, 7, fruit);
            chunk.SetModifier(x, 6, 7, FruitTint, 0);
        }

        chunk.Set(9, 6, 7, _content.GetBlock("concrete")!.NumericId);
        chunk.SetModifier(9, 6, 7, 0, 0x40);
        chunk.SetShape(9, 6, 7, ShapeCode.Pack(BlockShape.Stairs, 1));
        return chunk;
    }

    [Fact]
    public void APlainBlockInAColouredOrFormedCell_StaysPlain_AfterAReload()
    {
        var coord = new ChunkCoord(2, 8, 3);
        var origin = WorldConstants.ChunkOrigin(coord);
        var overFruit = new Vector3i(origin.X + 3, origin.Y + 6, origin.Z + 7);
        var otherFruit = new Vector3i(origin.X + 5, origin.Y + 6, origin.Z + 7);
        var overForm = new Vector3i(origin.X + 9, origin.Y + 6, origin.Z + 7);
        var concrete = _content.GetBlock("concrete")!.NumericId;
        using var repo = Repo("plain");

        var live = Fresh(repo, 7);
        live.AdoptGenerated(coord, Generated(coord));
        Assert.Equal(FruitTint, live.GetModifier(overFruit).Tint); // control: the cell does carry a colour of its own
        live.SetBlock(overFruit, concrete, owner: "Lyx");
        live.SetBlock(overForm, concrete, owner: "Lyx");
        AssertPlain(live, overFruit, concrete, "while playing");
        AssertPlain(live, overForm, concrete, "while playing");

        var reloaded = Fresh(repo, 7);
        reloaded.AdoptGenerated(coord, Generated(coord));
        AssertPlain(reloaded, overFruit, concrete, "after a reload");
        AssertPlain(reloaded, overForm, concrete, "after a reload");
        Assert.Equal(FruitTint, reloaded.GetModifier(otherFruit).Tint); // the fruit nobody touched keeps its colour
    }

    [Fact]
    public void ADyedBlockInAColouredCell_KeepsItsOwnDye_AfterAReload()
    {
        var coord = new ChunkCoord(2, 8, 3);
        var origin = WorldConstants.ChunkOrigin(coord);
        var pos = new Vector3i(origin.X + 3, origin.Y + 6, origin.Z + 7);
        using var repo = Repo("dyed");

        var live = Fresh(repo, 7);
        live.AdoptGenerated(coord, Generated(coord));
        live.SetBlock(pos, _content.GetBlock("concrete")!.NumericId, tint: 0x2060C0, owner: "Lyx");

        var reloaded = Fresh(repo, 7);
        reloaded.AdoptGenerated(coord, Generated(coord));
        Assert.Equal(0x2060C0, reloaded.GetModifier(pos).Tint);
    }

    /// <summary>The same with a fruit of the real generator, through the load path a player's chunk takes.</summary>
    [Fact]
    [Trait("Category", "Slow")]
    public void APlainBlockWhereAGrownFruitHung_StaysPlain_AfterAReload()
    {
        for (long seed = 2026; seed < 2066; seed++)
        {
            using var repo = Repo("grown-" + seed);
            var live = Fresh(repo, seed);
            if (FirstColouredFruit(live) is not { } pos)
            {
                continue; // a world without fruit, or without a wood at its origin
            }

            var concrete = _content.GetBlock("concrete")!.NumericId;
            live.SetBlock(pos, concrete, owner: "Lyx");
            AssertPlain(live, pos, concrete, "while playing");
            AssertPlain(Fresh(repo, seed), pos, concrete, "after a reload");
            return;
        }

        Assert.Fail("no seed with a coloured fruit near its origin");
    }

    private static void AssertPlain(ServerWorld world, Vector3i pos, BlockId block, string when)
    {
        Assert.Equal(block.Value, world.GetBlock(pos).Value);
        Assert.True(world.GetModifier(pos) == (0, 0), $"a plain block at {pos} wears {world.GetModifier(pos)} {when}");
        Assert.True(world.GetShape(pos) == 0, $"a plain cube at {pos} has the form {world.GetShape(pos)} {when}");
    }

    private Vector3i? FirstColouredFruit(ServerWorld world)
    {
        var fruit = FloraCatalog.FruitKeys().Select(k => _content.GetBlock(k)!.NumericId.Value).ToHashSet();
        int cs = WorldConstants.ChunkSize;
        world.ApplyGeneratorMode();
        for (int cx = 0; cx < 5; cx++)
        {
            for (int cz = 0; cz < 5; cz++)
            {
                int ground = world.Generator.SurfaceHeight(world.Planet, (cx * cs) + 8, (cz * cs) + 8);
                for (int y = ground; y <= ground + 32; y += cs)
                {
                    var chunk = world.GetOrLoadChunk(WorldConstants.WorldToChunk(new Vector3i(cx * cs, y, cz * cs)));
                    foreach (var (index, mod) in chunk.Modifiers ?? new Dictionary<int, (int Tint, int Glow)>())
                    {
                        int lx = index % cs, lz = index / cs % cs, ly = index / (cs * cs); // WorldConstants.LocalIndex, backwards
                        if (mod.Tint != 0 && fruit.Contains(chunk.Get(lx, ly, lz).Value))
                        {
                            var origin = WorldConstants.ChunkOrigin(chunk.Coord);
                            return new Vector3i(origin.X + lx, origin.Y + ly, origin.Z + lz);
                        }
                    }
                }
            }
        }

        return null;
    }
}
