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

    /// <summary>A camera without URP data of its own takes the pipeline's default renderer, the one of High: the HUD camera ran the
    /// ambient occlusion and a search for shadow casters every frame, for flat canvases.</summary>
    [Fact]
    public void TheHudCamera_DrawsWithoutAmbientOcclusionAndShadows()
    {
        Assert.Contains("VisorUrpCompositor.KeepPlain(_hudCam);", MethodBody(Script("VisorHud.cs"), "private void EngagePipeline()"));

        string compositor = Script("VisorUrpCompositor.cs");
        string plain = MethodBody(compositor, "public static void KeepPlain(Camera hudCamera)");
        Assert.Contains("data.SetRenderer(PlainRendererIndex);", plain);
        Assert.Contains("data.renderShadows = false;", plain);
        Assert.DoesNotContain("requiresDepthOption", plain); // without the depth texture URP draws into the HUD texture directly, which can lack a stencil

        // The index names the renderer Low and Potato use, and that one carries no renderer feature at all.
        Assert.Contains("private const int PlainRendererIndex = 1;", compositor);
        string settings = Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "Settings");
        string asset = File.ReadAllText(Path.Combine(settings, "BlocksBeyondTheStarsURP.asset"));
        string meta = File.ReadAllText(Path.Combine(settings, "BlocksBeyondTheStarsURP_Renderer_Low.asset.meta"));
        string guid = Regex.Match(meta, @"guid: (?<id>[0-9a-f]{32})", RegexOptions.ExplicitCapture, Timeout).Groups["id"].Value;
        var renderers = Regex.Matches(asset.Substring(asset.IndexOf("m_RendererDataList:", StringComparison.Ordinal)),
            @"^  - \{fileID: \d+, guid: (?<id>[0-9a-f]{32})", RegexOptions.ExplicitCapture | RegexOptions.Multiline, Timeout);
        Assert.Equal(guid, renderers[1].Groups["id"].Value);
        Assert.Contains("m_RendererFeatures: []", File.ReadAllText(Path.Combine(settings, "BlocksBeyondTheStarsURP_Renderer_Low.asset")));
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
