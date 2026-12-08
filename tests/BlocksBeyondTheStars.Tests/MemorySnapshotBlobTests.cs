// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.IO.Compression;
using System.Text;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #1525: the browser host asks <see cref="MemoryWorldRepository.ExportSnapshotBlob"/> for the save blob
/// every two minutes and on every tab hide. A world nobody touched since the last export (or since the
/// load) must hand back the previous blob instead of re-serializing and re-gzipping tens of thousands of
/// rows on the render thread; any mutation invalidates it.
/// </summary>
public sealed class MemorySnapshotBlobTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbs-blob-" + Guid.NewGuid().ToString("N"));

    private MemoryWorldRepository NewRepo()
    {
        var repo = new MemoryWorldRepository(new SaveGamePaths(_root, "world_001"));
        repo.Initialize();
        return repo;
    }

    [Fact]
    public void Export_ReusesTheBlob_WhileNothingChanged()
    {
        using var repo = NewRepo();
        repo.SetBlock("terra", new Vector3i(1, 64, 2), 7);

        byte[] first = repo.ExportSnapshotBlob();
        byte[] second = repo.ExportSnapshotBlob();

        Assert.Same(first, second);
    }

    [Fact]
    public void Export_RebuildsAfterAMutation_AndTheNewBlobRoundTrips()
    {
        using var repo = NewRepo();
        repo.SetBlock("terra", new Vector3i(1, 64, 2), 7);
        byte[] before = repo.ExportSnapshotBlob();

        repo.SetBlock("terra", new Vector3i(3, 64, 4), 9);
        byte[] after = repo.ExportSnapshotBlob();

        Assert.NotSame(before, after);
        Assert.NotEqual(before, after);

        using var fresh = NewRepo();
        fresh.ImportSnapshotBlob(after);
        Assert.Equal(after, fresh.ExportSnapshotBlob()); // same content, and see the next test: same instance
    }

    [Fact]
    public void Import_LeavesTheRepositoryClean_SoTheFirstExportIsTheImportedBlob()
    {
        using var source = NewRepo();
        source.SetBlock("terra", new Vector3i(1, 64, 2), 7);
        byte[] blob = source.ExportSnapshotBlob();

        using var loaded = NewRepo();
        loaded.ImportSnapshotBlob(blob);

        Assert.Same(blob, loaded.ExportSnapshotBlob());

        loaded.DeleteBlockEdits("terra", new Vector3i(0, 0, 0), new Vector3i(8, 128, 8));
        Assert.NotSame(blob, loaded.ExportSnapshotBlob());
    }

    [Fact]
    public void AContainerKeepsItsPosition_InTheStoreAndThroughTheBlob()
    {
        // #4306: the position is a Vector3i (public fields), which the serializer left out — every crate read back at (0, 0, 0).
        var at = new Vector3i(12, 70, -4);
        using var source = NewRepo();
        source.SaveContainer(new StoredContainer { Id = "crate", Planet = "terra", Kind = "crate", Position = at });

        Assert.Equal(at, Assert.Single(source.ListContainers("terra")).Position);

        using var loaded = NewRepo();
        loaded.ImportSnapshotBlob(source.ExportSnapshotBlob());
        Assert.Equal(at, Assert.Single(loaded.ListContainers("terra")).Position);
    }

    [Fact]
    public void ASaveWrittenBeforeThePositionWasKept_StillLoads()
    {
        // Such a save holds "Position":{} for every container. It must load as before (position zero, contents kept),
        // and a blob with names this build does not know inside a position must load too.
        using var source = NewRepo();
        source.SaveContainer(new StoredContainer
        {
            Id = "crate",
            Planet = "terra",
            Kind = "crate",
            Position = new Vector3i(12, 70, -4),
            Items = { new ItemStack("iron_ore", 3) },
        });
        string json = Inflate(source.ExportSnapshotBlob());
        const string Kept = "\"Position\":{\"X\":12,\"Y\":70,\"Z\":-4}";
        Assert.Contains(Kept, json, StringComparison.Ordinal);

        using var old = NewRepo();
        old.ImportSnapshotBlob(Deflate(json.Replace(Kept, "\"Position\":{}", StringComparison.Ordinal)));
        var crate = Assert.Single(old.ListContainers("terra"));
        Assert.Equal(Vector3i.Zero, crate.Position);
        Assert.Equal(3, Assert.Single(crate.Items).Count);

        using var newer = NewRepo();
        newer.ImportSnapshotBlob(Deflate(json.Replace(Kept, "\"Position\":{\"W\":[1,{\"a\":2}],\"X\":5,\"Z\":7}", StringComparison.Ordinal)));
        Assert.Equal(new Vector3i(5, 0, 7), Assert.Single(newer.ListContainers("terra")).Position);
    }

    private static string Inflate(byte[] blob)
    {
        using var input = new MemoryStream(blob);
        using var gzip = new GZipStream(input, CompressionMode.Decompress);
        using var reader = new StreamReader(gzip, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    private static byte[] Deflate(string json)
    {
        using var buffer = new MemoryStream();
        using (var gzip = new GZipStream(buffer, CompressionLevel.Fastest, leaveOpen: true))
        {
            gzip.Write(Encoding.UTF8.GetBytes(json));
        }

        return buffer.ToArray();
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }
}
