// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The server side of the 8-bit form index (#4334): the registry hands out the original player slots 19..60 first and
/// then the new ones 64..149 (128 per world), refuses the 129th form, and a block carrying a form of 64 or more — whose
/// descriptor may be negative — is placed, saved, reloaded and mined like any other; the join push comes in parts.
/// </summary>
public sealed class WideFormIndexServerTests : IDisposable
{
    private readonly string _root;
    private readonly GameContent _content;

    public WideFormIndexServerTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "bbts_wideform_" + Guid.NewGuid().ToString("N"));
        _content = TestContent.Shared;
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch
        {
            // best-effort temp cleanup
        }
    }

    /// <summary>A legal 8³ form, distinct per <paramref name="n"/> (0..400): a slab with <paramref name="n"/> extra
    /// micro cells on top of it.</summary>
    internal static string DistinctVoxels(int n)
    {
        var chars = new string('0', CustomShape.LargeChars).ToCharArray();
        int filled = (CustomShape.GridLarge * CustomShape.GridLarge) + n;
        for (int i = 0; i < filled; i++)
        {
            chars[i] = '1';
        }

        return new string(chars);
    }

    /// <summary>A save that already holds forms under the given ids, as an earlier session left it; returns a fresh,
    /// not yet opened repository on it for the server.</summary>
    private SqliteWorldRepository Seeded(string world, IEnumerable<int> ids)
    {
        using (var seed = new SqliteWorldRepository(new SaveGamePaths(_root, world)))
        {
            seed.Initialize();
            foreach (int id in ids)
            {
                seed.SaveCustomShape(new StoredCustomShape { Id = id, OwnerId = "p0", OwnerName = "Old", Name = "F" + id, Voxels = DistinctVoxels(id) });
            }
        }

        return new SqliteWorldRepository(new SaveGamePaths(_root, world));
    }

    private SvGameServer Start(SqliteWorldRepository repo, string world)
    {
        var config = new ServerConfig { WorldName = world, Seed = 7, AutoSaveIntervalMinutes = 9999, PlaceStarterShip = false };
        var server = new SvGameServer(config, _content, new LoopbackServerTransport(new LoopbackLink()), repo);
        server.Start();
        return server;
    }

    /// <summary>A player on foot at the origin with the shaping tool and mud (shapeable, mineable by hand).</summary>
    private static BlocksBeyondTheStars.GameServer.PlayerSession Builder(SvGameServer server, int mud = 0)
    {
        var p = server.AddLocalPlayer("Builder");
        p.State.AboardShip = false;
        p.State.Position = new Vector3f(0.5f, 64, 0.5f);
        p.State.Inventory.Add("shape_tool", 1, 1);
        if (mud > 0)
        {
            p.State.Inventory.Add("mud", mud, 999);
        }

        return p;
    }

    /// <summary>Crafts a new form out of one mud and returns the form index the item came back with (0 = refused).</summary>
    private static int CraftForm(SvGameServer server, BlocksBeyondTheStars.GameServer.PlayerSession p, int n)
    {
        server.TickForTest(3.0); // registrations are throttled to one per 2 s
        var before = p.State.Inventory.Slots.Where(s => s is { IsEmpty: false }).Select(s => s!.Item).ToHashSet();
        server.CustomShapeCraft(p.State.PlayerId, "mud", DistinctVoxels(n), "Neu" + n);
        var made = p.State.Inventory.Slots.FirstOrDefault(s => s is { IsEmpty: false } && ItemKey.Base(s.Item) == "mud"
            && ItemKey.Shape(s.Item) != 0 && !before.Contains(s.Item));
        return made is null ? 0 : ItemKey.Shape(made.Item);
    }

    [Fact]
    public void TheRegistry_FillsTheOldSlotsFirst_ThenTheNewOnes()
    {
        using var repo = Seeded("fill", Enumerable.Range(ShapeCode.FirstCustom, 41)); // 19..59 taken: one old slot is left
        var server = Start(repo, "fill");
        var p = Builder(server, mud: 4);

        Assert.Equal(ShapeCode.LastLowCustom, CraftForm(server, p, 300)); // 60 — the old range is used up first
        Assert.Equal(ShapeCode.FirstHighCustom, CraftForm(server, p, 301)); // 64 — never 61..63, the built-in furniture
        Assert.Equal(ShapeCode.FirstHighCustom + 1, CraftForm(server, p, 302));
        server.Stop();
    }

    [Fact]
    public void TheRegistry_Holds128Forms_AndRefusesThe129th()
    {
        using var repo = Seeded("full", ShapeCode.CustomShapeIndices().Where(id => id != ShapeCode.LastHighCustom)); // 127 forms
        var server = Start(repo, "full");
        var p = Builder(server, mud: 4);

        Assert.Equal(ShapeCode.LastHighCustom, CraftForm(server, p, 300)); // the 128th takes the last slot, 149
        Assert.Equal(ShapeCode.MaxCustomShapes, repo.ListCustomShapes().Count);

        Assert.Equal(0, CraftForm(server, p, 301)); // the 129th is refused…
        Assert.Equal(ShapeCode.MaxCustomShapes, repo.ListCustomShapes().Count);
        Assert.DoesNotContain(repo.ListCustomShapes(), s => s.Id > ShapeCode.LastHighCustom); // …never spilling into the reserve
        Assert.Equal(4, p.State.Inventory.CountOf("mud") + p.State.Inventory.CountOf(ItemKey.Compose("mud", 0, 0, ShapeCode.LastHighCustom)));
        server.Stop();
    }

    [Fact]
    public void FormsSixtyFourAndOneFortyNine_ArePlacedSavedReloadedAndMined()
    {
        // Every slot but 64 and 149 is taken, so the next two forms land on exactly those.
        var repo = Seeded("life", ShapeCode.CustomShapeIndices().Where(id => id != ShapeCode.FirstHighCustom && id != ShapeCode.LastHighCustom));
        var server = Start(repo, "life");
        var p = Builder(server, mud: 4);
        int low = CraftForm(server, p, 300);
        int high = CraftForm(server, p, 301);
        Assert.Equal((ShapeCode.FirstHighCustom, ShapeCode.LastHighCustom), (low, high));

        var a = new Vector3i(2, 64, 0);
        var b = new Vector3i(2, 64, 2);
        server.PlaceBlock(p.State.PlayerId, a.X, a.Y, a.Z, ItemKey.Compose("mud", 0, 0, low), upFace: 2, yaw: 3);
        server.PlaceBlock(p.State.PlayerId, b.X, b.Y, b.Z, ItemKey.Compose("mud", 0, 0, high), upFace: 5, yaw: 1);
        int da = server.World.GetShape(a);
        int db = server.World.GetShape(b);
        Assert.Equal((low, 3, 2), (ShapeCode.ShapeOf(da), ShapeCode.OrientationOf(da), ShapeCode.UpFaceOf(da)));
        Assert.Equal((high, 1, 5), (ShapeCode.ShapeOf(db), ShapeCode.OrientationOf(db), ShapeCode.UpFaceOf(db)));
        Assert.True(db < 0, "form 149 sets bit 31 — the descriptor is negative as an int");
        server.Stop();
        repo.Dispose();

        // A fresh repository on the same save file: the registry and both cells come back bit for bit.
        using var repo2 = new SqliteWorldRepository(new SaveGamePaths(_root, "life"));
        var server2 = Start(repo2, "life");
        Assert.Contains(repo2.ListCustomShapes(), s => s.Id == ShapeCode.LastHighCustom);
        Assert.Equal(da, server2.World.GetShape(a));
        Assert.Equal(db, server2.World.GetShape(b));

        // Mined, each block drops the material carrying its form — the item key's two hex digits hold it.
        var p2 = Builder(server2);
        server2.MineBlock(p2.State.PlayerId, a.X, a.Y, a.Z);
        server2.MineBlock(p2.State.PlayerId, b.X, b.Y, b.Z);
        Assert.True(server2.World.GetBlock(a).IsAir);
        Assert.True(server2.World.GetBlock(b).IsAir);
        Assert.Equal(1, p2.State.Inventory.CountOf("mud#s40"));
        Assert.Equal(1, p2.State.Inventory.CountOf("mud#s95"));
        server2.Stop();
    }

    [Fact]
    public void TheSqlFormFilter_FindsFormsOfEveryWidth()
    {
        // ListBlockEditsMatching filters by the form index inside SQL (the NPC beds and seats, the base index): the
        // query must read the high bits too, also from a negative descriptor.
        using var sqlite = new SqliteWorldRepository(new SaveGamePaths(_root, "sql"));
        using var memory = new MemoryWorldRepository(new SaveGamePaths(_root, "mem"));
        sqlite.Initialize();
        memory.Initialize();
        int high = ShapeCode.WithCell(ShapeCode.Pack(ShapeCode.LastHighCustom, 2, 1), 3);
        int lookalike = ShapeCode.Pack(ShapeCode.LastHighCustom & 0x3F, 0, 0); // the same low six bits: form 21
        foreach (IWorldRepository repo in new IWorldRepository[] { sqlite, memory })
        {
            repo.SetBlock("rocky", new Vector3i(1, 2, 3), 5, shape: high);
            repo.SetBlock("rocky", new Vector3i(1, 2, 4), 5, shape: lookalike);

            var found = repo.ListBlockEditsMatching("rocky", new Vector3i(0, 0, 0), new Vector3i(9, 9, 9),
                Array.Empty<ushort>(), new[] { ShapeCode.LastHighCustom }, 10);

            var edit = Assert.Single(found);
            Assert.Equal(high, edit.Shape);
            Assert.Equal(new Vector3i(1, 2, 3), edit.WorldPosition);
            Assert.Equal(high, repo.LoadChunkEdits("rocky", new ChunkCoord(0, 0, 0)).Single(e => e.WorldPosition.Z == 3).Shape);
        }
    }

    [Fact]
    public void TheJoinPush_ComesInParts_ThatAddUpToTheWholeRegistry()
    {
        // 128 forms of eight 8³ cells each — over half a megabyte, the worst case a world can hold.
        var all = ShapeCode.CustomShapeIndices().Select(id => new StoredCustomShape
        {
            Id = id,
            Name = "Form " + id,
            OwnerName = "Justus",
            Voxels = new string('1', 7 + (8 * CustomShape.LargeChars)),
        }).ToList();

        var parts = SvGameServer.CustomShapeBatches(all, SvGameServer.MaxCustomShapeListChars);

        Assert.True(parts.Count >= 3, $"{parts.Count} part(s)");
        Assert.All(parts, part => Assert.True(part.Sum(s => s.Voxels.Length + s.Name.Length + s.OwnerName.Length) <= SvGameServer.MaxCustomShapeListChars));
        Assert.Equal(all.Select(s => s.Id), parts.SelectMany(part => part).Select(s => s.Id)); // every form once, in id order
        Assert.Empty(SvGameServer.CustomShapeBatches(Array.Empty<StoredCustomShape>(), 100));
        Assert.Single(SvGameServer.CustomShapeBatches(all.Take(1), 10)); // a form bigger than the cap still travels, alone
    }
}
