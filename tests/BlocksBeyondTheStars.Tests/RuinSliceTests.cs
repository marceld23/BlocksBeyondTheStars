// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using Xunit.Abstractions;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// A big ruin is built a slice at a time while a body loads. Cut up and in turns with another build it is the building of one go, with the
/// decay of the older generations and with the bites and the look of generation 64 (#4822).
/// </summary>
public sealed class RuinSliceTests
{
    private static readonly GameContent Content = TestContent.Shared;

    private readonly ITestOutputHelper _output;

    public RuinSliceTests(ITestOutputHelper output) => _output = output;

    private static IEnumerable<int> Slices(string key, int revision, bool look, LandmarkBuild into)
    {
        if (Content.Landmarks.FirstOrDefault(t => t.Key == key) is { } landmark)
        {
            return LandmarkGenerator.BuildInSlices(landmark, 7, 1, Content, "grass", into, ruin: null, revision, look: look);
        }

        var site = Content.CivilizationTemplates.First(t => t.Key == key);
        var civ = Content.Civilizations.First(c => c.Key == site.Civilization);
        return CivilizationLayouts.BuildInSlices(site, civ, 7, 1, Content, "sand", into, revision, airless: false, underwater: false, look);
    }

    private static LandmarkLayout Whole(string key, int revision, bool look)
    {
        if (Content.Landmarks.FirstOrDefault(t => t.Key == key) is { } landmark)
        {
            return LandmarkGenerator.Build(landmark, 7, 1, Content, "grass", ruin: null, revision, look);
        }

        var site = Content.CivilizationTemplates.First(t => t.Key == key);
        var civ = Content.Civilizations.First(c => c.Key == site.Civilization);
        return CivilizationLayouts.Build(site, civ, 7, 1, Content, "sand", revision, airless: false, underwater: false, look);
    }

    /// <summary>One step of a walk, its time added to <paramref name="times"/>.</summary>
    private static bool Step(IEnumerator<int> walk, List<double> times)
    {
        long from = Stopwatch.GetTimestamp();
        bool more = walk.MoveNext();
        times.Add(Stopwatch.GetElapsedTime(from).TotalMilliseconds);
        return more;
    }

    private static void Same(LandmarkLayout expected, LandmarkLayout found)
    {
        Assert.Equal(expected.CavityCount, found.CavityCount);
        Assert.Empty(StructureLookProof.Same(LookView.Of(expected.Structure, LookGround.Row(expected.GroundRow)),
            LookView.Of(found.Structure, LookGround.Row(found.GroundRow))));
        Assert.Equal(expected.Structure.Markers.Select(m => (m.Type, m.LocalPos)), found.Structure.Markers.Select(m => (m.Type, m.LocalPos)));
    }

    [Theory]
    [InlineData("earth_pyramid_great")]
    [InlineData("earth_sps_hq_hangar")]
    [InlineData("soaniri_castle")]
    [InlineData("golden_bird_gate")]
    [InlineData("portasseum")]
    [InlineData("gt_sunken_city_grid")]
    public void ABuildInSlices_IsTheBuildOfOneGo_AlsoInTurnsWithAnother(string key)
    {
        var (old, refined) = (new LandmarkBuild(), new LandmarkBuild());
        var (oldTimes, times) = (new List<double>(), new List<double>());
        using var first = Slices(key, StructureRuiner.Revision, look: false, old).GetEnumerator();
        using var second = Slices(key, StructureRuiner.BiteRevision, look: true, refined).GetEnumerator();
        bool a = true, b = true;
        while (a || b)
        {
            a = a && Step(first, oldTimes);
            b = b && Step(second, times);
        }

        Same(Whole(key, StructureRuiner.Revision, look: false), old.Layout!);
        Same(Whole(key, StructureRuiner.BiteRevision, look: true), refined.Layout!);
        var g = refined.Layout!.Structure;
        Assert.True(times.Count > oldTimes.Count + g.Width, $"{times.Count} slices, {oldTimes.Count} before");
        foreach (var (what, list) in new[] { ("before", oldTimes), ("bites and look", times) })
        {
            _output.WriteLine($"SLICES {key} {g.Width}x{g.Height}x{g.Length} {what}: {list.Count} slices, {list.Sum():F0} ms, longest "
                + string.Join(", ", list.Select((ms, i) => (ms, i)).OrderByDescending(s => s.ms).Take(4).Select(s => $"{s.ms:F0} ms (#{s.i}, {list.Count - s.i} from the end)")));
        }
    }
}
