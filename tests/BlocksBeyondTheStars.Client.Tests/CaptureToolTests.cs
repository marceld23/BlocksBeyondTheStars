// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The tool that takes the pictures of the README and the store pages (<c>ClipDirector</c>, <c>ScreenshotDirector</c>, docs/screenshots/README.md).
/// It runs in Unity, so the tests read its sources and its shot manifests: Unity's JSON reader passes over a misspelt field without a word,
/// and the hooks the tool has in the game must stay out of normal play.
/// </summary>
public sealed class CaptureToolTests
{
    private static readonly string[] RunnerFields = { "seeds", "pick" }; // read by scripts/capture-stills.ps1 and tools/screenshots/stills.py

    private static string Root(params string[] parts) => Path.Combine(new[] { ClientTestPaths.RepoRoot() }.Concat(parts).ToArray());

    private static string Script(string name) => File.ReadAllText(Root("client", "Assets", "BlocksBeyondTheStars", "Scripts", name));

    private static HashSet<string> ClipFields()
        => Regex.Matches(Script("ClipManifest.cs"), "^        public (?:float|int|bool|string)(?:\\[\\])? (?<name>\\w+)( = [^;]+)?;", RegexOptions.ExplicitCapture | RegexOptions.Multiline, TimeSpan.FromSeconds(2))
            .Select(m => m.Groups["name"].Value).ToHashSet(StringComparer.Ordinal);

    private static List<(string File, JsonElement Clip)> Clips(params string[] folders)
        => folders.SelectMany(folder => Directory.GetFiles(Root("scripts", folder), "*.json"))
            .SelectMany(file => JsonDocument.Parse(File.ReadAllText(file)).RootElement.GetProperty("clips").EnumerateArray().Select(c => (Path.GetFileName(file), c)))
            .ToList();

    [Fact]
    public void Manifests_UseOnlyFieldsTheClipKnows()
    {
        var known = ClipFields();
        Assert.Contains("vistaViews", known);
        known.UnionWith(RunnerFields);
        var clips = Clips("shot-manifests", "clip-manifests");
        Assert.NotEmpty(clips);
        var unknown = clips.SelectMany(c => c.Clip.EnumerateObject().Where(p => !known.Contains(p.Name)).Select(p => $"{c.File}: {p.Name}")).Distinct(StringComparer.Ordinal);
        Assert.Empty(unknown);
    }

    [Fact]
    public void EveryClipField_IsDescribed()
    {
        string readme = File.ReadAllText(Root("docs", "screenshots", "README.md"));
        Assert.Empty(ClipFields().Where(f => !Regex.IsMatch(readme, $"`{f}[`:]", RegexOptions.None, TimeSpan.FromSeconds(2))));
    }

    [Theory]
    [InlineData("marketing.json", "world", ".jpg")]
    [InlineData("hud.json", "en", ".png")]
    public void Picks_NameAViewOfTheirOwnSeeds_AndAPublishedPicture(string manifest, string folder, string extension)
    {
        var clips = Clips("shot-manifests").Where(c => c.File == manifest).Select(c => c.Clip).ToList();
        Assert.Equal(clips.Count, clips.Select(c => c.GetProperty("name").GetString()).Distinct(StringComparer.Ordinal).Count());
        foreach (var clip in clips)
        {
            string name = clip.GetProperty("name").GetString()!;
            var pick = Regex.Match(clip.GetProperty("pick").ToString(), "^(?<seed>\\d+)(v(?<view>\\d+))?$", RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(2));
            Assert.True(pick.Success, name);
            Assert.Contains(long.Parse(pick.Groups["seed"].Value, CultureInfo.InvariantCulture), clip.GetProperty("seeds").EnumerateArray().Select(s => s.GetInt64()));
            if (clip.TryGetProperty("siteYaws", out var yaws) && pick.Groups["view"].Success)
            {
                Assert.InRange(int.Parse(pick.Groups["view"].Value, CultureInfo.InvariantCulture), 1, yaws.GetArrayLength());
            }

            Assert.True(File.Exists(Root("docs", "screenshots", folder, name + extension)), name);
        }
    }

    [Fact]
    public void VegaLines_AreTextsWithoutASlot()
    {
        var texts = JsonDocument.Parse(File.ReadAllText(Root("data", "locales", "en.json"))).RootElement;
        var lines = Clips("shot-manifests").Where(c => c.Clip.TryGetProperty("vegaLine", out _)).Select(c => c.Clip.GetProperty("vegaLine").GetString()!).ToList();
        Assert.NotEmpty(lines);
        Assert.All(lines, key => Assert.DoesNotContain("{0}", texts.GetProperty(key).GetString()));
    }

    /// <summary>The run deletes a world by name and photographs My worlds and the network address: never those of a real install.</summary>
    [Fact]
    public void MenuRun_KeepsOffARealInstall()
    {
        string menus = Script("ScreenshotDirector.Menus.cs");
        int guard = menus.IndexOf("\"-dataDir\"", StringComparison.Ordinal);
        int stop = menus.IndexOf("yield break;", guard, StringComparison.Ordinal);
        Assert.InRange(stop, guard, menus.IndexOf("PlayMenuWorld(shell);", StringComparison.Ordinal));
        Assert.Equal(1, Regex.Count(menus, "LocalServerLauncher\\.DeleteWorld\\(", RegexOptions.None, TimeSpan.FromSeconds(2)));
        Assert.Contains("ScreenshotDirector.CapturingMenus ? ScreenshotDirector.SampleLanIp : LocalLanIp()", Script("AppShell.cs"));
        Assert.Matches("bool MenuCaptureRequested\\(out string world\\)\\s*\\{\\s*world = DefaultMenuWorld;\\s*#if UNITY_WEBGL\\s*return false;", menus);
    }

    /// <summary>The lit headlamp and the hovering player are state of the capture component, which only a capture run creates.</summary>
    [Fact]
    public void PlayerHooks_LiveInTheCaptureComponent()
    {
        string player = ClientTestPaths.ScriptPartsText("PlayerController");
        Assert.Contains("(_capture != null && _capture.LampLit)", player);
        Assert.Contains("if (_capture != null && _capture.Hovering)", player);

        string scripts = Root("client", "Assets", "BlocksBeyondTheStars", "Scripts");
        var setters = Directory.GetFiles(scripts, "*.cs")
            .Where(f => Regex.IsMatch(File.ReadAllText(f), "\\.Capture\\.(LampLit|Hovering) = |CaptureSetBlock\\(px|\\.CaptureAtStar\\(", RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(2)))
            .Select(Path.GetFileName);
        Assert.All(setters, name => Assert.StartsWith("ClipDirector", name, StringComparison.Ordinal));
    }
}
