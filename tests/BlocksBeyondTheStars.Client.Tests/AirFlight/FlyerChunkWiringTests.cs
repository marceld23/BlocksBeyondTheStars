// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests.AirFlight;

/// <summary>#4791: the Unity scripts ask the one measure wherever a chunk stays or goes, is drawn or casts a shadow — and still
/// measure in space where something solid is needed. Read as text.</summary>
public sealed class FlyerChunkWiringTests
{
    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

    [Theory]
    [InlineData("float distSq = mapOnly ? ChunkKeepDistSq(kv.Key, pp) : reachSq;")]
    [InlineData("if (distSq > unloadSq && !World.Measure.TargetKeeps(kv.Key, Circumference, now))")]
    [InlineData("if (ChunkKeepDistSq(coord, pp) > unloadSq && !World.Measure.TargetKeeps(coord, Circumference, Time.timeAsDouble))")]
    [InlineData("ApplyRendererState(coord, view, ChunkKeepDistSq(coord, PlayerPosition), shadow * shadow);")]
    [InlineData("bool collide = reachSq <= colliderSq;")]
    [InlineData("if (cell >= 0 && !World.Measure.Flying)")]
    public void TheChunkPass_AsksTheMeasure(string line) => Assert.Contains(line, Script("GameBootstrap.ChunkStreaming.cs"));

    [Fact]
    public void TheOtherDrawingRules_AskItToo()
    {
        Assert.Contains("ApplyRendererState(kv.Key, kv.Value, ChunkKeepDistSq(kv.Key, pp), shadowSq)", Script("GameBootstrap.ChunkPipeline.cs"));
        Assert.Contains("if (dy < 0f && World.Measure.MapOnly(Time.timeAsDouble))", Script("GameBootstrap.ChunkPipeline.cs"));
        Assert.Contains("internal float ChunkDistSqToPlayer(ChunkCoord coord) => ChunkKeepDistSq(coord, PlayerPosition);", Script("GameBootstrap.GiantTreeEdge.cs"));
    }
}
