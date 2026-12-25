// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.IO;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// Medium computes its ambient occlusion at half resolution (#374). URP 17.7 reads that from the volume stack and ignores
/// the renderer asset's own switch, so an engine update silently took it away (#4369): the links of the chain are pinned.
/// </summary>
public sealed class SsaoResolutionWiringTests
{
    private static string Read(params string[] path)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", Path.Combine(path)));

    private static string Script(string file) => Read("BlocksBeyondTheStars", "Scripts", file);

    [Fact]
    public void TheResolution_FollowsTheRendererThePresetSelects()
    {
        string settings = Script("ClientSettings.cs");
        Assert.Contains("QualityPreset.Medium => 2,", settings);
        Assert.Contains("SsaoResolution.Follow(RendererIndex);", settings);
        Assert.Contains("public const int HalfRendererIndex = 2;", Script("SsaoResolution.cs"));
        Assert.Contains("SsaoResolution.Attach(gameObject, profile);", Script("UrpScenePost.cs"));
    }

    [Fact]
    public void TheSharedSettings_AreCustom_AndAtFullResolution()
    {
        // Any quality preset but Custom (3) makes URP ignore the single values, the downsampling included.
        string profile = Read("DefaultVolumeProfile.asset").Replace("\r\n", "\n", StringComparison.Ordinal);
        int start = profile.IndexOf("m_Name: ScreenSpaceAmbientOcclusionVolumeOverride", StringComparison.Ordinal);
        Assert.True(start >= 0);
        string ssao = profile.Substring(start);
        Assert.Contains("  m_Quality:\n    m_OverrideState: 1\n    m_Value: 3\n", ssao);
        Assert.Contains("  m_Downsample:\n    m_OverrideState: 1\n    m_Value: 0\n", ssao);
    }

    /// <summary>With the blue noise (0) the few samples of a near thing stand apart by more pixels than the blur reaches: the edges
    /// of the furniture and the sleeve of the own arm were covered with dark, grainy smudges. The gradient pattern (1) repeats
    /// within the blur's own width, so the same samples come out as an even shade.</summary>
    [Fact]
    public void TheSharedSettings_TakeThePatternTheBlurEvensOut()
    {
        string profile = Read("DefaultVolumeProfile.asset").Replace("\r\n", "\n", StringComparison.Ordinal);
        string ssao = profile.Substring(profile.IndexOf("m_Name: ScreenSpaceAmbientOcclusionVolumeOverride", StringComparison.Ordinal));
        Assert.Contains("  m_Method:\n    m_OverrideState: 1\n    m_Value: 1\n", ssao);
        Assert.Contains("  m_BlurQuality:\n    m_OverrideState: 1\n    m_Value: 2\n", ssao);
        Assert.Contains("  m_Radius:\n    m_OverrideState: 1\n    m_Value: 0.22\n", ssao); // over 0.3 m it darkens corners half as much again
        Assert.Contains("case \"calmcorners\": SsaoResolution.FormerPattern = true; return true;", Script("LookProbe.cs"));
    }
}
