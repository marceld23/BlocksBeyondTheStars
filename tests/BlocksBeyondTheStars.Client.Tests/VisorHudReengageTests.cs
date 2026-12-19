// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text.RegularExpressions;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4461 — the whole HUD vanished after the graphics preset went down to Potato/Low and back up (or the visor
/// effect was switched off and on): re-engaging the visor pipeline builds a new <c>VisorUrpCompositor</c> with a new
/// material, but the write-once caches of the material's constants (#1516) still held the old values, so
/// <c>_HudOpacity</c> was never written and stayed 0. Checked as source text (the Unity scripts cannot load headless —
/// the UI wiring guards' pattern).
/// </summary>
[Trait("Suite", "ClientCore")]
public sealed class VisorHudReengageTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(2);

    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

    private static string MethodBody(string source, string signature)
    {
        int start = source.IndexOf(signature, StringComparison.Ordinal);
        Assert.True(start >= 0, $"'{signature}' not found");
        int open = source.IndexOf('{', start);
        int depth = 0;
        for (int i = open; i < source.Length; i++)
        {
            depth += source[i] == '{' ? 1 : source[i] == '}' ? -1 : 0;
            if (depth == 0)
            {
                return source.Substring(open, i - open + 1);
            }
        }

        throw new InvalidOperationException($"'{signature}' has no closing brace");
    }

    [Fact]
    public void EngagingThePipeline_ForgetsTheCachedMaterialConstants_RightAfterTheNewCompositor()
    {
        string engage = MethodBody(Script("VisorHud.cs"), "private void EngagePipeline()");
        int compositor = engage.IndexOf("new VisorUrpCompositor(", StringComparison.Ordinal);
        int forget = engage.IndexOf("ForgetUrpConstants();", StringComparison.Ordinal);
        Assert.True(compositor >= 0, "EngagePipeline no longer builds the URP compositor — re-check #4461");
        Assert.True(forget > compositor, "the caches must be cleared after the new compositor (and its new material) exists");
    }

    [Fact]
    public void ForgettingTheConstants_ClearsEveryWriteOnceCache()
    {
        string source = Script("VisorHud.cs");
        string forget = MethodBody(source, "private void ForgetUrpConstants()");

        // Every `_urpLast*` cache the LateUpdate path compares against must be reset here.
        var caches = Regex.Matches(source, @"private\s+\w+\s+(?<cache>_urpLast\w+)", RegexOptions.ExplicitCapture, Timeout)
            .Select(m => m.Groups["cache"].Value).ToList();
        Assert.NotEmpty(caches);
        foreach (string cache in caches)
        {
            Assert.Matches(new Regex(Regex.Escape(cache) + @"\s*=\s*(?:null|-1f?);", RegexOptions.None, Timeout), forget);
        }
    }
}
