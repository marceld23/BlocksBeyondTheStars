// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>#4806: the shipped hand lists of the refined structures (<c>data/structure_trims</c>) — whole, small, and of names the
/// engine knows — and what the load says about a broken one.</summary>
public sealed class StructureTrimContentTests
{
    private const long MaxFileBytes = 400 * 1024;
    private const long MaxTotalBytes = 1536 * 1024;

    private static readonly GameContent Content = TestContent.Shared;

    private static string Folder => Path.Combine(TestPaths.DataDir(), "structure_trims");

    [Fact]
    public void EveryFile_IsLoaded_AndStaysSmall()
    {
        var files = new DirectoryInfo(Folder).GetFiles("*.json");
        Assert.Equal(files.Select(f => Path.GetFileNameWithoutExtension(f.Name)).OrderBy(k => k, StringComparer.Ordinal),
            Content.StructureTrims.Keys.OrderBy(k => k, StringComparer.Ordinal));
        Assert.All(files, f => Assert.True(f.Length <= MaxFileBytes, $"{f.Name} has {f.Length} bytes"));
        Assert.InRange(files.Sum(f => f.Length), 1, MaxTotalBytes);
    }

    [Fact]
    public void EveryList_NamesAProfileTheEngineKnows_AndSaysSomething()
    {
        Assert.All(LookProfiles.Names, name => Assert.NotNull(LookProfiles.ByName(name)));
        Assert.All(Content.StructureTrims.Values, trim =>
        {
            Assert.True(trim.Profile.Length == 0 || LookProfiles.Names.Contains(trim.Profile), $"'{trim.Key}' names the unknown profile '{trim.Profile}'");
            Assert.True(trim.Profile.Length > 0 || trim.Off || trim.Joints.Count + trim.Masks.Count + trim.Cells.Count > 0, $"'{trim.Key}' says nothing");
        });
    }

    [Fact]
    public void BrokenList_IsNamedAtLoad()
    {
        var content = TestContent.Fresh();
        var trim = new StructureTrim
        {
            Key = "city_clock_tower_1",
            Joints = { "left" },
            Masks = { new() { 1, 2, 3 } },
            Cells =
            {
                new StructureTrimCell { X = 99 },
                new StructureTrimCell { Expect = "no_such_block" },
                new StructureTrimCell { Expect = "no_such_block", Yaw = 7 },
                new StructureTrimCell { X = 1, Expect = StructureTrim.FreeCell },
            },
        };
        content.SetStructureTrims(new[] { trim, new StructureTrim { Key = "no_such_template" } });
        string problems = Assert.ThrowsAny<Exception>(content.Validate).Message;
        foreach (string expected in new[] { "unknown side 'left'", "not six numbers", "lies outside", "unknown block 'no_such_block'", "listed twice", "unknown form or turn", "needs a block and a form", "'no_such_template'" })
        {
            Assert.Contains(expected, problems, StringComparison.Ordinal);
        }
    }
}
