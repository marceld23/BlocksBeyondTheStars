// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text.RegularExpressions;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The ground detail's Unity wiring, guarded as source text (the scripts and shaders cannot load headless): the tufts take the
/// sun's shadow and sit in the depth prepass (#3063), the High preset's meadow is drawn by GrassShells with its own shaders,
/// ranges that agree between C# and HLSL, and no keyword beyond the block shader's shadow pair (#3056).
/// </summary>
public sealed class MeadowWiringTests
{
    private static readonly string[] AllowedKeywords =
    {
        "_", "_MAIN_LIGHT_SHADOWS", "_MAIN_LIGHT_SHADOWS_CASCADE", "_MAIN_LIGHT_SHADOWS_SCREEN", "_SHADOWS_SOFT",
    };

    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

    private static string Shader(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Shaders", file));

    /// <summary>The URP SubShader of a dual-pipeline shader (everything before the Built-in RP SubShader).</summary>
    private static string UrpPart(string shader)
    {
        int builtIn = shader.IndexOf("// ---------------- Built-in RP", StringComparison.Ordinal);
        return builtIn < 0 ? shader : shader.Substring(0, builtIn);
    }

    [Fact]
    public void Tufts_ReceiveTheSunShadow_AndJoinTheDepthPrepass()
    {
        string urp = UrpPart(Shader("ScatterLit.shader"));
        // #3120: the tufts take the meadow's light, which carries the block shader's shadow term.
        Assert.Contains("#include \"MeadowLight.hlsl\"", urp);
        Assert.Contains("BbtsMeadowShade(", urp);
        AssertMeadowLightShadows();
        Assert.Contains("\"LightMode\" = \"DepthOnly\"", urp);
        Assert.DoesNotContain("ShadowCaster", urp); // tufts stay non-casters
        Assert.Contains("ShadowCastingMode.Off", Script("GroundScatter.cs"));
    }

    [Theory]
    [InlineData("GrassShell.shader")]
    [InlineData("MeadowFlower.shader")]
    public void MeadowShaders_HaveADepthPass_NoCaster_AndTheBlockShadersShadow(string file)
    {
        string shader = Shader(file);
        Assert.Contains("\"LightMode\" = \"UniversalForward\"", shader);
        Assert.Contains("\"LightMode\" = \"DepthOnly\"", shader);
        Assert.DoesNotContain("ShadowCaster", shader);
        Assert.Contains("#pragma multi_compile_instancing", shader);
        Assert.Contains("#include \"MeadowLight.hlsl\"", shader);
        AssertMeadowLightShadows();
    }

    /// <summary>The meadow's light carries the block shader's shadow term: the real-time shadow map blended toward lit by the
    /// shadow-distance fade (#1612), in one helper that every lookup of the shade goes through — at the fragment itself, or
    /// (softened) at the ground under it.</summary>
    private static void AssertMeadowLightShadows()
    {
        string light = Shader("MeadowLight.hlsl");
        Assert.Contains("return lerp(MainLightRealtimeShadow(TransformWorldToShadowCoord(pos)), 1.0, GetMainLightShadowFade(pos));", light);
        Assert.Contains("shadow = BbtsMeadowSunShadow(wp);", light);
        Assert.Contains("BbtsMeadowSunShadow(shadowPos + ", light);
    }

    [Theory]
    [InlineData("ScatterLit.shader")]
    [InlineData("GrassShell.shader")]
    [InlineData("MeadowFlower.shader")]
    public void GroundDetailShaders_AddNoNewKeywords(string file)
    {
        var lines = Regex.Matches(Shader(file), @"#pragma\s+multi_compile(?:_fragment|_vertex)?\s+(?<kw>[^\r\n]+)",
            RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(5));
        foreach (Match line in lines)
        {
            foreach (string keyword in line.Groups["kw"].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                Assert.Contains(keyword, AllowedKeywords);
            }
        }
    }

    [Fact]
    public void TheCarpet_SamplesTheAtlasAtAnExplicitLod()
    {
        string shader = Shader("GrassShell.shader");
        Assert.Contains("SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex", shader);
        Assert.DoesNotContain("SAMPLE_TEXTURE2D(_MainTex", shader);
    }

    /// <summary>#4367: a cell's seed is hashed per pixel (× 613), so a value rounded by the interpolation re-rolled every
    /// strand in every frame and the carpet flickered. What is the same across a cell's layer has to reach the fragment flat.</summary>
    [Theory]
    [InlineData("float4 tile")]
    [InlineData("float4 info")]
    [InlineData("float3 bl")]
    [InlineData("float fade")]
    public void TheCarpetsPerCellValues_AreNotInterpolated(string field)
    {
        string common = Shader("GrassShellCommon.hlsl");
        int start = common.IndexOf("struct ShellVaryings", StringComparison.Ordinal);
        string varyings = common.Substring(start, common.IndexOf("};", start, StringComparison.Ordinal) - start);
        Assert.Contains("    nointerpolation " + field + " : TEXCOORD", varyings);
        Assert.Contains("    float2 cellUv : TEXCOORD0;", varyings); // runs across the cell: stays interpolated
    }

    [Fact]
    public void Ranges_AgreeBetweenCSharpAndHlsl()
    {
        string shells = Script("GrassShells.cs");
        Assert.Contains("public const float CarpetRange = 16f;", shells); // #3078: was 20
        Assert.Contains("public const float FlowerRange = 28f;", shells);
        Assert.Contains("#define BBTS_SHELL_FADE_END 16.0", Shader("GrassShellCommon.hlsl"));
        Assert.Contains("#define BBTS_FLOWER_FADE_END 28.0", Shader("MeadowFlowerCommon.hlsl"));
    }

    [Fact]
    public void ChunkUploads_BuildTheGroundDetail_AndTheWorldSetsTheFlowerColours()
    {
        Assert.Contains("ApplyGroundDetail(view, coord, data);", Script("GameBootstrap.ChunkStreaming.cs"));
        string meadow = Script("GameBootstrap.Meadow.cs");
        Assert.Contains("view.Shells.Setup(data.GrassTops,", meadow);
        Assert.Contains("HighDetails.DesktopClass", meadow); // the browser never gets a meadow component
        Assert.Contains("FloraTints.For(_worldSeed, LocationName, keys[i], _floraPlanet, _floraHarmony)", meadow); // #3423: the type's palette
        Assert.Contains("ApplyMeadowPalette();", Script("GameBootstrap.Environment.cs"));
        // #4046: the meadow reads the player's switches every frame (FrameReach), so a preset flip needs no event.
        Assert.Contains("=> Wanted && TickFrame() ?", Script("GrassShells.cs"));
    }
}
