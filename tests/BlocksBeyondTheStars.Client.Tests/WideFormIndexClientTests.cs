// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The client side of the 8-bit form index (#4334): the geometry cache key keeps every (form, cell, up-face, yaw, soft)
/// apart, the form book merges the join push part by part, and a form of 64 or more — a negative descriptor — reaches
/// the client through the real codec unchanged.
/// </summary>
[Trait("Suite", "ClientCore")]
public sealed class WideFormIndexClientTests : IDisposable
{
    private static readonly GameContent Content = TestContent.Shared;
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_wideform_client_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }
        catch
        {
            // best-effort temp cleanup
        }
    }

    [Fact]
    public void TheGeometryKey_IsUniqueOverEveryFormCellUpFaceYawAndSoftness()
    {
        var seen = new HashSet<int>();
        for (int form = 0; form <= ShapeCode.MaxShapeIndex; form++)
        {
            for (int cell = 0; cell <= ShapeCode.MaxCellIndex; cell++)
            {
                for (int up = 0; up < 6; up++)
                {
                    for (int yaw = 0; yaw < 4; yaw++)
                    {
                        foreach (bool soft in new[] { false, true })
                        {
                            int key = ShapeGeometryKey.Of(form, yaw, up, cell, soft);
                            Assert.InRange(key, 0, ShapeGeometryKey.KeySpace - 1);
                            Assert.True(seen.Add(key), $"form {form} cell {cell} up {up} yaw {yaw} soft {soft} shares key {key}");
                        }
                    }
                }
            }
        }

        Assert.Equal(256 * 8 * 6 * 4 * 2, seen.Count);
    }

    private static string Slab(int extra)
    {
        var chars = new string('0', CustomShape.LargeChars).ToCharArray();
        for (int i = 0; i < (CustomShape.GridLarge * CustomShape.GridLarge) + extra; i++)
        {
            chars[i] = '1';
        }

        return new string(chars);
    }

    /// <summary>The biggest form there is: eight 8³ cells (2×2×2), distinct per <paramref name="n"/>.</summary>
    private static string BigForm(int n)
        => CustomShape.ComposeMulti(2, 2, 2, Enumerable.Range(0, 8).Select(i => Slab(i == 0 ? n : 0)).ToList());

    [Fact]
    public void TheBook_MergesEveryPart_AndARepeatedPartChangesNothing()
    {
        var book = new CustomShapeBook();
        Assert.Equal(2, book.Merge(new[] { 19, 64 }, new[] { Slab(1), Slab(2) }, new[] { "A", "" }, new[] { "Justus" }));
        Assert.Equal(1, book.Merge(new[] { 149 }, new[] { Slab(3) }, null, null));
        Assert.Equal(3, book.Count); // the second part ADDED to the first

        book.Merge(new[] { 19, 64 }, new[] { Slab(1), Slab(2) }, new[] { "A", "" }, new[] { "Justus" });
        Assert.Equal(new[] { 19, 64, 149 }, book.All().Select(f => f.Id)); // sent again: no duplicate, nothing lost
        Assert.Equal("Form 64", book.NameOf(64));
        Assert.Equal("Justus", book.OwnerOf(19));

        // Ids outside both player ranges and malformed bitmaps are skipped; a wipe removes.
        Assert.Equal(0, book.Merge(new[] { 61, 150, 255, 20 }, new[] { Slab(4), Slab(5), Slab(6), "nope" }, null, null));
        Assert.True(book.Register(64, string.Empty, string.Empty, string.Empty));
        Assert.False(book.TryGetVoxels(64, out _));
        Assert.False(book.Register(200, Slab(7), "x", "y"));
        Assert.Equal(2, book.Count);
    }

    [Fact]
    public void AFullRegistry_ReachesTheClient_InSeveralParts_AndComplete()
    {
        var repo = new MemoryWorldRepository(new SaveGamePaths(_root, "wideform_registry"));
        foreach (int id in ShapeCode.CustomShapeIndices())
        {
            repo.SaveCustomShape(new StoredCustomShape { Id = id, OwnerName = "Justus", Name = "Form " + id, Voxels = BigForm(id) });
        }

        var parts = new List<CustomShapeList>();
        using (var h = new ClientServerHarness(Content, c => c.WorldName = "wideform_registry", repo, passObjects: false))
        {
            h.Client.CustomShapeListReceived += parts.Add;
            h.Join("Justus");
            Assert.True(h.PumpUntil(() => parts.Sum(p => p.Ids.Length) >= ShapeCode.MaxCustomShapes, maxTicks: 60),
                $"only {parts.Sum(p => p.Ids.Length)} of {ShapeCode.MaxCustomShapes} forms arrived");
        }

        repo.Dispose();
        Assert.True(parts.Count >= 3, $"half a megabyte of forms should come in parts, came in {parts.Count}");

        var book = new CustomShapeBook();
        foreach (var part in parts.Concat(parts)) // every part twice: a re-send must not duplicate anything
        {
            book.Merge(part.Ids, part.Voxels, part.Names, part.Owners);
        }

        Assert.Equal(ShapeCode.CustomShapeIndices(), book.All().Select(f => f.Id));
        Assert.Equal(BigForm(ShapeCode.LastHighCustom), book.All().Last().Voxels);
    }

    [Fact]
    public void AChunkWithAFormOf64OrMore_ReachesTheClientUnchanged()
    {
        using var h = new ClientServerHarness(Content, c => c.WorldName = "wideform_chunk", passObjects: false);
        h.Join("Justus");
        Assert.True(h.PumpUntil(() => h.Chunks.Count > 0, maxTicks: 60), "no chunk after join");

        // A cell in a chunk the client has NOT been sent yet: stamp it on the server, then walk the player there.
        var session = h.Server.Sessions[1];
        int x = (((int)Math.Floor(session.State.Position.X) + 160) & ~(WorldConstants.ChunkSize - 1)) + 4; // both cells in one chunk
        x = WorldConstants.WrapX(x, h.Server.World.Circumference); // the spawn may lie just before the world's seam
        var target = new Vector3i(x, (int)Math.Floor(session.State.Position.Y) + 2, (int)Math.Floor(session.State.Position.Z));
        var coord = WorldConstants.WorldToChunk(target);
        Assert.False(h.Chunks.ContainsKey((coord.X, coord.Y, coord.Z)));

        int negative = ShapeCode.WithCell(ShapeCode.WithDesign(ShapeCode.Pack(ShapeCode.LastHighCustom, 3, 5), 0x1234), 6);
        int positive = ShapeCode.Pack(ShapeCode.FirstHighCustom, 1, 0);
        Assert.True(negative < 0);
        var stone = Content.GetBlock("stone")!.NumericId;
        h.Server.World.SetBlock(target, stone, shape: negative);
        h.Server.World.SetBlock(new Vector3i(target.X + 1, target.Y, target.Z), stone, shape: positive);

        session.State.Position = new Vector3f(target.X + 0.5f, target.Y + 1f, target.Z + 0.5f);
        Assert.True(h.PumpUntil(() => h.Chunks.ContainsKey((coord.X, coord.Y, coord.Z)), maxTicks: 120),
            "the chunk around the stamped cell never reached the client");

        Assert.Contains(negative, h.Chunks[(coord.X, coord.Y, coord.Z)].ShapeData);
        Assert.Equal(negative, h.World.GetShape(target.X, target.Y, target.Z));
        Assert.Equal(positive, h.World.GetShape(target.X + 1, target.Y, target.Z));
        Assert.Equal(ShapeCode.LastHighCustom, ShapeCode.ShapeOf(h.World.GetShape(target.X, target.Y, target.Z)));
    }
}
