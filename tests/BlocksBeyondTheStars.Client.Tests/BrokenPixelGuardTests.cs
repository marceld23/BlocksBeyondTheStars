// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text.RegularExpressions;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4846, guarded as source text (shaders and the post volume cannot load headless): one invalid pixel became a white
/// disc over half the picture while drilling. The bloom counts a pixel only up to a limit, and the surfaces around the drill
/// hand on no invalid colour.</summary>
public sealed class BrokenPixelGuardTests
{
    private static string Read(string folder, string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", folder, file));

    [Fact]
    public void TheBloom_CountsAPixelOnlyUpToALimit()
    {
        string post = Read("Scripts", "UrpScenePost.cs");
        Assert.Contains("private const float BloomInputCap = 64f;", post, StringComparison.Ordinal);
        Assert.Contains("bloom.clamp.Override(BloomInputCap);", post, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("BlockAtlas.shader")]
    [InlineData("BlockAtlasTransparent.shader")]
    [InlineData("LitColor.shader")]
    [InlineData("FxDebris.shader")]
    public void ASurface_HandsItsColourOnThroughTheCheck(string shader)
    {
        string text = Read("Shaders", shader);
        Assert.Matches(new Regex(@"return half4\(BbtsValidColour\(\w+(\.rgb)?\), ", RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(5)), text);
        Assert.Contains("FxCommon.hlsl", text, StringComparison.Ordinal);
    }

    [Fact]
    public void TheCheck_AsksTheBits_AndCostsTheBrowserNothing()
    {
        string fx = Read("Shaders", "FxCommon.hlsl");
        int at = fx.IndexOf("float3 BbtsValidColour(float3 col)", StringComparison.Ordinal);
        Assert.True(at > 0);
        string body = fx.Substring(at, fx.IndexOf("\n}", at, StringComparison.Ordinal) - at);
        Assert.Contains("asuint(col)", body, StringComparison.Ordinal);
        Assert.Contains("!defined(SHADER_API_GLES3)", body, StringComparison.Ordinal);
    }
}
