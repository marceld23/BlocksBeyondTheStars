// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4729: which giant tree is a conifer, on trees the world generator builds, and what stays of its crown while a player digs in
/// it. Every chunk decides on its own; two that disagree about a cell at their border leave a hole in the crown. So the tests dig,
/// ask again only the chunks the rule names (<see cref="GiantCrownEdits"/>), and compare with what all chunks would say now.
/// </summary>
public sealed class GiantTrunkFinderTests
{
    private const ushort Log = 1, Leaves = 2, Stone = 3;
    private const int Around = 6400;
    private static readonly (int X, int Y, int Z)[] Sides = { (1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1) };

    /// <summary>A tree on a floor, somewhere among the chunks.</summary>
    private sealed class Woods
    {
        public readonly Dictionary<Vector3i, ushort> Cells = new();
        public readonly HashSet<Vector3i> Placed = new();
        public Vector3i Root;
        public int Trunk, Top;

        public BlockId World(int x, int y, int z)
            => new(Cells.TryGetValue(new Vector3i(x, y, z), out ushort id) ? id : y <= Root.Y ? Stone : (ushort)0);

        public bool Edited(int x, int y, int z) => Placed.Contains(new Vector3i(x, y, z));

        public GiantTrunkFinder Ask(ChunkCoord chunk)
        {
            var finder = new GiantTrunkFinder();
            finder.Begin(World, Edited, Log, Leaves, WorldConstants.ChunkOrigin(chunk));
            return finder;
        }

        public HashSet<ChunkCoord> LeafChunks()
            => Cells.Where(c => c.Value == Leaves).Select(c => WorldConstants.WorldToChunk(c.Key)).ToHashSet();
    }

    private static Woods Tree(string shape, double size, int hash, Vector3i root)
    {
        var build = typeof(WorldGenerator).GetMethod("BuildGiantTreeForTest", BindingFlags.NonPublic | BindingFlags.Static)!;
        var kind = Enum.Parse(build.GetParameters()[0].ParameterType, shape);
        var woods = new Woods { Root = root, Trunk = Math.Clamp((int)Math.Round(size), 3, 5) };
        foreach (var (dx, dy, dz, log) in (List<(int, int, int, bool)>)build.Invoke(null, new object[] { kind, size, hash })!)
        {
            woods.Cells.TryAdd(new Vector3i(root.X + dx, root.Y + dy, root.Z + dz), log ? Log : Leaves); // the trunk comes first
        }

        woods.Top = root.Y;
        while (woods.World(root.X, woods.Top + 1, root.Z).Value == Log)
        {
            woods.Top++;
        }

        return woods;
    }

    /// <summary>What each chunk draws its own leaf cells as, and what it takes the cells beside it for.</summary>
    private static Dictionary<(ChunkCoord Chunk, Vector3i Cell), GiantLeafForm> Decide(Woods woods, IEnumerable<ChunkCoord> chunks)
    {
        var said = new Dictionary<(ChunkCoord, Vector3i), GiantLeafForm>();
        foreach (var chunk in chunks)
        {
            var finder = woods.Ask(chunk);
            var o = WorldConstants.ChunkOrigin(chunk);
            foreach (var (cell, id) in woods.Cells)
            {
                int out1 = Out(cell.X - o.X) + Out(cell.Y - o.Y) + Out(cell.Z - o.Z);
                if (id == Leaves && out1 <= 1)
                {
                    said[(chunk, cell)] = finder.FormOf(cell.X, cell.Y, cell.Z, out _);
                }
            }
        }

        return said;

        static int Out(int local) => local >= 0 && local < WorldConstants.ChunkSize ? 0 : local == -1 || local == WorldConstants.ChunkSize ? 1 : 9;
    }

    private static void AssertBordersAgree(Dictionary<(ChunkCoord Chunk, Vector3i Cell), GiantLeafForm> said, string when)
    {
        foreach (var ((chunk, cell), form) in said)
        {
            if (said.TryGetValue((WorldConstants.WorldToChunk(cell), cell), out var own))
            {
                Assert.True(own == form, $"{when}: {chunk} takes the leaf at {cell} for a {form}, its own chunk draws a {own}");
            }
        }
    }

    [Theory]
    [InlineData("Conifer")]
    [InlineData("Broadleaf")]
    [InlineData("Jungle")]
    public void EveryGiantOfTheGenerator_IsToldRight(string shape)
    {
        for (double size = 2.8; size <= 5.0; size += 0.1)
        {
            for (int hash = 0; hash < 64; hash += 5)
            {
                var woods = Tree(shape, size, hash, new Vector3i(3, 9, -6));
                var finder = new GiantTrunkFinder();
                finder.Begin(woods.World, woods.Edited, Log, Leaves);
                finder.Look(-30, 30, 0, woods.Top + 9, -36, 24);
                var tree = Assert.Single(finder.Trunks);
                Assert.Equal(shape == "Conifer", tree.Conifer);
                Assert.Equal((3, -6, woods.Top, woods.Trunk), (tree.X, tree.Z, tree.Top, tree.Hi - tree.Lo + 1));
                if (shape != "Conifer")
                {
                    continue;
                }

                Assert.True(tree.Tip);
                for (int i = 0; i < 17 * 17 * GiantTrunk.BareRows; i++) // a whole tree misses no leaf, so none of its boughs is left out
                {
                    int dx = (i % 17) - 8, dz = (i / 17 % 17) - 8, y = woods.Top - (i / 289);
                    Assert.False(woods.World(3 + dx, y, dz - 6).IsAir && finder.LeafCut(tree, dx, y, dz), $"size {size}, {dx},{dz}, {woods.Top - y} below the top");
                }
            }
        }
    }

    public enum Dig
    {
        TunnelToTheAxis,
        TunnelThrough,
        ShaftInside,
        OuterLogs,
        CutFromBelow,
        TopOff,
        LeavesAtRandom,
        CellsAtRandom,
    }

    /// <summary>Every way to dig, on eight trees each.</summary>
    public static TheoryData<Dig, int> Digs()
    {
        var all = new TheoryData<Dig, int>();
        foreach (Dig dig in Enum.GetValues<Dig>())
        {
            for (int seed = 0; seed < 8; seed++)
            {
                all.Add(dig, seed);
            }
        }

        return all;
    }

    /// <summary>The cells a player takes out, in order.</summary>
    private static List<Vector3i> Cut(Dig dig, Woods w, Random random)
    {
        var cells = new List<Vector3i>();
        var r = w.Root;
        int lo = -(w.Trunk / 2), hi = lo + w.Trunk - 1, height = w.Top - r.Y, y = r.Y + random.Next(height / 3, height - 4);
        void Layer(int at)
        {
            for (int i = 0; i < w.Trunk * w.Trunk; i++)
            {
                cells.Add(new Vector3i(r.X + lo + (i % w.Trunk), at, r.Z + lo + (i / w.Trunk)));
            }
        }

        switch (dig)
        {
            case Dig.TunnelToTheAxis:
            case Dig.TunnelThrough:
                for (int dx = -12; dx <= (dig == Dig.TunnelThrough ? 12 : 0); dx++)
                {
                    cells.Add(new Vector3i(r.X + dx, y, r.Z));
                    cells.Add(new Vector3i(r.X + dx, y + 1, r.Z));
                }

                break;
            case Dig.ShaftInside:
                for (int at = r.Y + 1; at <= w.Top + 2; at++)
                {
                    cells.Add(new Vector3i(r.X, at, r.Z));
                }

                break;
            case Dig.OuterLogs:
                for (int i = 0; i < 6; i++)
                {
                    cells.Add(new Vector3i(r.X + (random.Next(2) == 0 ? lo : hi), y + i, r.Z + lo + random.Next(w.Trunk)));
                }

                break;
            case Dig.CutFromBelow:
                for (int at = r.Y + 1; at < r.Y + (height * 2 / 3); at++)
                {
                    Layer(at);
                }

                break;
            case Dig.TopOff:
                cells.Add(new Vector3i(r.X, w.Top + 2, r.Z));
                cells.Add(new Vector3i(r.X, w.Top + 1, r.Z));
                Layer(w.Top);
                Layer(w.Top - 1);
                break;
            default:
                var all = w.Cells.Where(c => dig == Dig.CellsAtRandom || c.Value == Leaves).Select(c => c.Key).ToList();
                all.Sort((a, b) => a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X != b.X ? a.X.CompareTo(b.X) : a.Z.CompareTo(b.Z));
                for (int i = 0; i < 60; i++)
                {
                    cells.Add(all[random.Next(all.Count)]);
                }

                break;
        }

        return cells.Where(w.Cells.ContainsKey).Distinct().ToList();
    }

    /// <summary>One block after the other: after each the chunks named by the rule decide anew, all others keep what they said.</summary>
    [Theory]
    [MemberData(nameof(Digs))]
    public void DiggingInAConifer_LeavesNoTwoChunksInDisagreement(Dig dig, int seed)
    {
        var random = new Random(seed);
        var w = Tree("Conifer", 3.0 + (seed % 5 * 0.5), random.Next(997), new Vector3i(160 + random.Next(16), random.Next(16), random.Next(16)));
        var chunks = w.LeafChunks();
        var said = Decide(w, chunks);
        AssertBordersAgree(said, "untouched");
        int boughs = said.Count(s => s.Value != GiantLeafForm.Cube), asked = 0;
        var path = Cut(dig, w, random);
        foreach (var cell in path)
        {
            var edits = new GiantCrownEdits(w.World, w.Edited, Log, Leaves, Around);
            var before = edits.Before(cell.X, cell.Y, cell.Z);
            Assert.NotNull(before);
            w.Cells.Remove(cell);
            var dirty = new HashSet<ChunkCoord> { WorldConstants.WorldToChunk(cell) };
            dirty.UnionWith(Sides.Select(d => WorldConstants.WorldToChunk(new Vector3i(cell.X + d.X, cell.Y + d.Y, cell.Z + d.Z))));
            dirty.IntersectWith(chunks);
            asked -= dirty.Count; // these the client asks for every block
            edits.After(before, cell.X, cell.Y, cell.Z, dirty);
            dirty.IntersectWith(chunks);
            asked += dirty.Count;
            foreach (var key in said.Keys.Where(k => dirty.Contains(k.Chunk) || k.Cell == cell).ToList())
            {
                said.Remove(key);
            }

            foreach (var (key, form) in Decide(w, dirty))
            {
                said[key] = form;
            }

            AssertBordersAgree(said, $"{dig}, seed {seed}, after {cell}");
        }

        foreach (var (key, form) in Decide(w, chunks))
        {
            Assert.True(said[key] == form, $"{dig}, seed {seed}: {key.Chunk} still draws {key.Cell} as a {said[key]}, it is a {form}");
        }

        int left = said.Count(s => s.Value != GiantLeafForm.Cube);
        Assert.True(left > boughs * (dig == Dig.TopOff ? 0.85 : 0.93), $"{dig}, seed {seed}: {boughs} boughs before, {left} after"); // what was dug away itself, and no more
        Assert.True(asked <= (path.Count * 2) + (chunks.Count * 3), $"{dig}, seed {seed}: {asked} more chunks meshed for {path.Count} blocks");
    }

    /// <summary>The chunks of a tree stream in one by one, in any order: in the end none stands beside another with an older answer.</summary>
    [Theory]
    [InlineData("Conifer")]
    [InlineData("Broadleaf")]
    [InlineData("Jungle")]
    public void AChunkThatArrivesLate_AsksOnlyTheChunksOfAConifer(string shape)
    {
        for (int seed = 0; seed < 12; seed++)
        {
            var random = new Random(seed);
            var whole = Tree(shape, 3 + (seed % 3), random.Next(997), new Vector3i(160 + random.Next(16), random.Next(16), random.Next(16)));
            var order = whole.Cells.Keys.Select(WorldConstants.WorldToChunk).Distinct().OrderBy(_ => random.Next()).ToList();
            var here = new Woods { Root = whole.Root };
            var said = new Dictionary<(ChunkCoord Chunk, Vector3i Cell), GiantLeafForm>();
            int asked = 0;
            foreach (var chunk in order)
            {
                foreach (var (cell, id) in whole.Cells.Where(c => WorldConstants.WorldToChunk(c.Key) == chunk))
                {
                    here.Cells[cell] = id;
                }

                var dirty = new HashSet<ChunkCoord>();
                new GiantCrownEdits(here.World, here.Edited, Log, Leaves, Around).Arrived(WorldConstants.ChunkOrigin(chunk), dirty);
                asked += dirty.Count;
                dirty.Add(chunk);
                dirty.UnionWith(Sides.Select(d => new ChunkCoord(chunk.X + d.X, chunk.Y + d.Y, chunk.Z + d.Z)));
                dirty.IntersectWith(here.LeafChunks());
                foreach (var (key, form) in Decide(here, dirty))
                {
                    said[key] = form;
                }
            }

            foreach (var ((chunk, cell), form) in Decide(whole, whole.LeafChunks()))
            {
                if (WorldConstants.WorldToChunk(cell) == chunk) // what a chunk takes the others for can only be too open: a face too many
                {
                    Assert.True(said[(chunk, cell)] == form, $"{shape}, seed {seed}: {chunk} draws {cell} as a {said[(chunk, cell)]}, it is a {form}");
                }
            }

            Assert.True(shape == "Conifer" || asked == 0, $"{shape}, seed {seed}: {asked} chunks asked for nothing");
        }
    }

    [Fact]
    public void WhatAPlayerBuiltOutOfGiantLogs_IsNoTree()
    {
        var w = Tree("Conifer", 4.0, 5, new Vector3i(8, 4, 8));
        var placed = Tree("Conifer", 4.0, 5, new Vector3i(8, 4, 8));
        placed.Placed.UnionWith(placed.Cells.Keys);
        Assert.False(placed.Ask(new ChunkCoord(0, 1, 0)).TryTree(8, 20, 8, out _));

        for (int i = 0; i < 40; i++) // a house wall against the trunk does not move its axis
        {
            var log = new Vector3i(3 + (i % 8), 7 + (i / 8), 5);
            w.Cells[log] = Log;
            w.Placed.Add(log);
        }

        Assert.True(w.Ask(new ChunkCoord(0, 1, 0)).TryTree(8, 20, 8, out var tree));
        Assert.Equal((8, 8, 4), (tree.X, tree.Z, tree.Hi - tree.Lo + 1));
    }

    /// <summary>The reader the client asks through sees what the world holds, edits and the seams of a round world included.</summary>
    [Fact]
    public void TheCellReader_SeesWhatTheWorldHolds()
    {
        var world = new ClientWorld();
        world.SetCircumference(Around);
        var random = new Random(3);
        foreach (var chunk in new[] { new ChunkCoord(0, 0, 0), new ChunkCoord((Around / 16) - 1, 0, 0), new ChunkCoord(0, 1, -1) })
        {
            var cells = new ushort[WorldConstants.BlocksPerChunk];
            for (int i = 0; i < cells.Length; i++)
            {
                cells[i] = (ushort)random.Next(4);
            }

            world.StoreChunk(chunk, cells);
        }

        world.ApplyBlockChange(-2, 5, 3, Log, out _);
        var reader = new ChunkCellReader(world);
        for (int i = 0; i < 40 * 40 * 40; i++)
        {
            int x = (i % 40) - 20, y = (i / 40 % 40) - 4, z = (i / 1600) - 20;
            Assert.Equal(world.GetBlock(x, y, z), reader.Get(x, y, z));
            Assert.Equal((x, y, z) == (-2, 5, 3), reader.Edited(x, y, z));
        }
    }

    /// <summary>The client reads the trunks before a change is applied and names the chunks after it.</summary>
    [Fact]
    public void TheClient_AsksTheRuleAroundEveryChange()
    {
        string streaming = Script("GameBootstrap.ChunkStreaming.cs");
        int before = streaming.IndexOf("GiantsBeforeEdit(m.X, m.Y, m.Z)", StringComparison.Ordinal);
        int apply = streaming.IndexOf("World.ApplyBlockChange(", StringComparison.Ordinal);
        int after = streaming.IndexOf("MarkGiantCrownsDirty(giants, m.X, m.Y, m.Z)", StringComparison.Ordinal);
        Assert.True(before > 0 && before < apply && apply < after);
        Assert.True(streaming.IndexOf("DeferGiantNeighbours(coord, blocks)", StringComparison.Ordinal) > streaming.IndexOf("World.StoreChunk(coord", StringComparison.Ordinal));
    }

    /// <summary>Buffers on the graphics card are no garbage: the spare ones go with the preset and with the world.</summary>
    [Fact]
    public void TheTufts_GiveTheirSpareBuffersBack()
    {
        string tufts = Script("CrownTufts.cs");
        Assert.Contains("ReleaseSpare(); // a preset without tufts", tufts, StringComparison.Ordinal);
        Assert.Matches(@"if \(--_living == 0\)\s+\{\s+ReleaseSpare\(\);", tufts);
    }

    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));
}
