// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Globalization;
using System.Text.RegularExpressions;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4578: the browser page gives phones and tablets one larger wasm memory block at the start. The page is plain script that no
/// test here can run, so its wiring is guarded as text: who gets the larger start, that the sizes fit the module the
/// project settings build, and that a refused size falls back.
/// </summary>
public sealed class BrowserHeapStartTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(5);

    private static readonly string Page = File.ReadAllText(Path.Combine(
        ClientTestPaths.RepoRoot(), "client", "Assets", "WebGLTemplates", "BlocksBeyondTheStars", "index.html"));

    private static readonly string Settings = File.ReadAllText(Path.Combine(
        ClientTestPaths.RepoRoot(), "client", "ProjectSettings", "ProjectSettings.asset"));

    private static int Setting(string key)
        => int.Parse(Regex.Match(Settings, $@"^\s*{key}: (?<mb>\d+)\s*$", RegexOptions.Multiline | RegexOptions.ExplicitCapture, Limit).Groups["mb"].Value, CultureInfo.InvariantCulture);

    [Fact]
    public void OnlyPhonesAndTablets_AskForTheLargerStart()
    {
        int none = Page.IndexOf("var bbsHeapSizes = [];", StringComparison.Ordinal);
        int mobile = Page.IndexOf("/iPhone|iPad|iPod|Android/i.test(navigator.userAgent) || bbsCoarseTouch", StringComparison.Ordinal);
        int larger = Page.IndexOf("bbsHeapSizes = [640, 512, 384];", StringComparison.Ordinal);
        int asked = Page.IndexOf(".get(\"bbsHeap\")", StringComparison.Ordinal);

        Assert.True(none > 0 && mobile > none, "a desktop browser starts with no size of its own");
        Assert.True(larger > mobile && asked > larger, "the larger start sits in the mobile branch, before the hand-set size");
        Assert.DoesNotContain("}", Page[larger..].Split('\n')[0], StringComparison.Ordinal);
        Assert.Single(Regex.Matches(Page, Regex.Escape("bbsHeapSizes = [640"), RegexOptions.None, Limit));
    }

    [Fact]
    public void TheSizes_FitTheModuleTheProjectBuilds()
    {
        int initial = Setting("webGLInitialMemorySize");
        int maximum = Setting("webGLMaximumMemorySize");
        var sizes = Regex.Match(Page, @"bbsHeapSizes = \[(?<list>\d+(, \d+)*)\];", RegexOptions.ExplicitCapture, Limit).Groups["list"].Value
            .Split(", ").Select(mb => int.Parse(mb, CultureInfo.InvariantCulture)).ToList();

        Assert.True(sizes.Count >= 2, "a refused size has a smaller one behind it");
        Assert.Equal(sizes.OrderByDescending(mb => mb), sizes); // the largest block is asked for first
        Assert.All(sizes, mb => Assert.InRange(mb, initial + 1, maximum));

        // The page overwrites the number in place: 256 MiB = 4,096 pages take two bytes, which hold less than 16,384 pages.
        Assert.InRange(initial * 16, 128, 16_383);
        Assert.All(sizes, mb => Assert.InRange(mb * 16, 128, 16_383));
    }

    [Fact]
    public void ARefusedSize_FallsBack_AndTheBuiltInSizeIsTheLast()
    {
        int reserve = Page.IndexOf("function bbsReserveHeap(", StringComparison.Ordinal);
        int engine = Page.IndexOf("function bbsLoadEngine()", StringComparison.Ordinal);
        Assert.True(reserve > 0 && engine > reserve, "the start size is set before the engine loads");

        string body = Page[reserve..engine];
        Assert.Contains("sizes.push(memory.pages);", body, StringComparison.Ordinal);
        Assert.Contains("return attempt(i + 1);", body, StringComparison.Ordinal);
        Assert.Contains("bbsReserveHeap(bbsHeapSizes);", body, StringComparison.Ordinal);
    }
}
