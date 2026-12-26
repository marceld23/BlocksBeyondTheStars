// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.Client;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>Sleepers used to lie along one line, because an animal that never took a step has no heading on the server, and their "z z z"
/// hung at a height guessed for a standing body.</summary>
public sealed class CreatureStartHeadingTests
{
    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

    [Fact]
    public void TheServersHeading_Wins()
    {
        Assert.Equal(1.25f, CreatureStartHeading.Of(1.25f, "e7"));
        Assert.Equal(-2f, CreatureStartHeading.Of(-2f, "e7"));
    }

    [Fact]
    public void WithoutOne_AnAnimalHasItsOwn_AndKeepsIt()
    {
        Assert.Equal(CreatureStartHeading.Of(0f, "e41"), CreatureStartHeading.Of(0f, "e41"));
        Assert.NotEqual(CreatureStartHeading.Of(0f, "e41"), CreatureStartHeading.Of(0f, "e42"));
        Assert.All(Enumerable.Range(0, 500), i => Assert.InRange(CreatureStartHeading.Of(0f, "e" + i), 0f, 2f * MathF.PI));
        Assert.True(float.IsFinite(CreatureStartHeading.Of(0f, null)));
    }

    /// <summary>A herd gets its ids one after the other (<c>e120, e121, …</c>).</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(90)]
    [InlineData(1000)]
    [InlineData(54321)]
    public void AHerd_LiesInEveryDirection(int first)
    {
        var eighths = Enumerable.Range(first, 200)
            .GroupBy(i => (int)(CreatureStartHeading.Of(0f, "e" + i) / (2f * MathF.PI) * 8f) % 8)
            .Select(g => g.Count()).ToList();
        Assert.Equal(8, eighths.Count);
        Assert.True(eighths.Max() <= 40, $"{eighths.Max()} of 200 face the same way");

        // Five neighbours are a herd already: they never lie side by side like boats.
        for (int i = first; i < first + 100; i++)
        {
            var five = Enumerable.Range(i, 5).Select(n => CreatureStartHeading.Of(0f, "e" + n)).ToList();
            Assert.True(five.Max() - five.Min() > 1f, $"e{i} and the four after it face the same way");
        }
    }

    /// <summary>The body is measured while it is built (its feet, its marks), so it has to stand the right way before.</summary>
    [Fact]
    public void TheView_TurnsAnAnimal_BeforeItBuildsIt()
    {
        string view = Script("CreatureView.cs");
        int entry = view.IndexOf("private Entry CreateEntry(", StringComparison.Ordinal);
        int turned = view.IndexOf("var facing = StartFacing(root.transform, c);", entry, StringComparison.Ordinal);
        int built = view.IndexOf(".Build(root, c);", entry, StringComparison.Ordinal);
        Assert.True(entry >= 0 && turned > entry && built > turned);
        Assert.Contains("PrevFaceDir = facing,", view); // no leap of the banking roll in the first frame
        Assert.Contains("CreatureStartHeading.Of(c.Facing, c.Id)", Script("CreatureView.Sleep.cs"));
    }

    [Theory]
    [InlineData("CreatureView.Sleep.cs", "float high = part.bounds.max.y;")] // the body as it lies, not a guess
    [InlineData("CreatureView.Sleep.cs", "private const string Twinkle = \"SparkBar\";")]
    [InlineData("CreatureSparkles.cs", "go.name = \"SparkBar\";")] // the twinkles over a coat do not count
    [InlineData("CreatureView.Sleep.cs", "mr.sharedMaterial = WorldTextMaterial.Shared;")] // #2531: walls hide it
    [InlineData("CreatureView.cs", "e.Sleep?.Remove();")] // it hangs under the view, not under the animal
    [InlineData("LookProbe.cs", "case \"sleepers\": SleepersOff = true; return true;")]
    public void TheLabel_LiesOnTheBody(string script, string line) => Assert.Contains(line, Script(script));
}
