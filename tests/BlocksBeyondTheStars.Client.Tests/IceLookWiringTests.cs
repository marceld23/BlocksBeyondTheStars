// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text.RegularExpressions;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// Source guards for the ice of a frozen lake and the frost that sparkles (LOOK.md §4): a shader cannot load here. What they hold is
/// who gets the new look, that the one before it is still there behind its switch, and the few rules whose loss would bring an old
/// fault back without breaking anything else.
/// </summary>
public sealed class IceLookWiringTests
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(5);

    private static string Read(string folder, string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", folder, file)).Replace("\r\n", "\n");

    /// <summary>The shader the game draws; the Built-in part behind it knows no ice.</summary>
    private static string Blocks
    {
        get
        {
            string shader = Read("Shaders", "BlockAtlas.shader");
            return shader[..shader.IndexOf("UnityCG.cginc", StringComparison.Ordinal)];
        }
    }

    private static string Look => Read("Shaders", "LookSurface.hlsl");

    /// <summary>One function's text, up to the brace that closes it at its own indent.</summary>
    private static string Body(string text, string head, string indent)
    {
        int at = text.IndexOf(head, StringComparison.Ordinal);
        Assert.True(at >= 0, $"not found: {head}");
        return text[at..text.IndexOf("\n" + indent + "}\n", at, StringComparison.Ordinal)];
    }

    /// <summary>Each part has its own switch, and one global carries both: 0 on Low and Potato and in the browser, built in there.</summary>
    [Fact]
    public void EachPart_HasItsSwitch_AndStartsAtMedium()
    {
        string probe = Read("Scripts", "LookProbe.cs");
        Assert.Contains("case \"lakeice\": WaterLook.LakeIceOff = true; return true;", probe);
        Assert.Contains("case \"frostpoints\": WaterLook.FrostPointsOff = true; return true;", probe);
        Assert.Contains("BBTS_FINE_SWITCH(float4, _Sc_LookIce);", Read("Shaders", "AtmosphereCommon.hlsl"));
        Assert.Contains("Shader.SetGlobalVector(LookIceId, WaterLook.Ice);", Read("Scripts", "Sky.Look.cs"));
        Assert.Contains(
            "internal static Vector4 Ice => GameLook.FineLight\n"
            + "            ? new Vector4(LakeIceOff ? 0f : FxKit.Preset == QualityPreset.High ? 2f : 1f, FrostPointsOff ? 0f : 1f, 0f, 0f)\n"
            + "            : Vector4.zero;", Read("Scripts", "WaterLook.cs"));
    }

    /// <summary>With the switches off a lake and the frost look as they did.</summary>
    [Theory]
    [InlineData("still = BbtsIceLake(albedo, i.wp, toEye, eyeDist, closed, inside, open, lakeFrost);")]
    [InlineData("veil *= slate * 0.42 * (1.0 - smoothstep(120.0, 300.0, dist));")]
    [InlineData("float gap = BbtsCellGap(wp.xz * 0.11 + BbtsNoise2(wp.xz * 0.09 + 9.0).yz * 0.9);")]
    [InlineData("glint = BbtsFrostGlint(i.wp - gN * 0.01, V, eyeDist) * 0.9;")]
    public void TheLookBefore_IsStillThere(string rule) => Assert.Contains(rule, Blocks);

    /// <summary>The browser does not know the water's open surface, so the call to its sky sits in its guard.</summary>
    [Fact]
    public void TheMirror_TakesTheDrawnClouds_WhereTheyExist()
        => Assert.Contains(
            "#ifdef BBTS_SEA_SURFACE\n"
            + "                    float3 clouded = BbtsSeaSky(sky, _Sc_FogSky.rgb, d, 0.02).rgb;\n"
            + "                #else\n"
            + "                    float3 clouded = BbtsMirrorClouds(sky, _Sc_FogSky.rgb, d);\n"
            + "                #endif", Blocks);

    /// <summary>A lake that mirrors the sky and then took the bonus for wet-looking ice as well had the sky on it twice: from ten metres
    /// on, half of what one saw was plain sky.</summary>
    [Fact]
    public void ALake_HasTheSkyOnItOnce()
    {
        string blocks = Blocks;
        Assert.Contains("Fr += ice ? (0.05 + 0.25 * pow(1.0 - nv, 3.0)) * (1.0 - BbtsIceSheetShown(lake)) : 0.0;", blocks);
        Assert.Contains("return lake * saturate(_Sc_LookIce.x);", Body(blocks, "float BbtsIceSheetShown(", "            ")); // the sheet before it keeps the bonus
    }

    /// <summary>Snow or ice, nothing in between: a wide soft edge made clouds of thin snow, a milky film over the lake.</summary>
    [Fact]
    public void ADrift_EndsInANarrowEdge()
    {
        string sheet = Body(Blocks, "float3 BbtsIceSheet(", "            ");
        Assert.Contains("float drift = smoothstep(snowLine - edge, snowLine + edge, snow.x) * 0.85 * seen;", sheet);
        Assert.Contains("float edge = 0.015 * lerp(0.6, 1.4, saturate(0.5 + 8.0 * snow.z)) + 0.06 * saturate(row / 6.0);", sheet);
        Assert.Contains("glossIn = lerp(glossIn, lerp(i.mat.r, 0.30, frost), BbtsIceSheetShown(lake));", Blocks); // dull snow on glossy ice
    }

    /// <summary>Bent strongly over long ways the lattice of cracks folds over itself and draws arcs and lenses. In cells: a slope of the
    /// noise reaches about 2.</summary>
    [Fact]
    public void ACrack_StaysAlmostStraight()
    {
        var calls = Regex.Matches(Body(Blocks, "float BbtsIceSplit(", "            "), @"BbtsIceCrack\(p, [\d.]+, [\d.]+, (?<bend>[\d.]+), V, px\)", RegexOptions.ExplicitCapture, RegexTimeout);
        Assert.Equal(2, calls.Count); // the second one on High only
        Assert.All(calls, call => Assert.InRange(double.Parse(call.Groups["bend"].Value, System.Globalization.CultureInfo.InvariantCulture), 0.0, 0.03));
        Assert.Contains("if (_Sc_LookIce.x > 1.5 && dist < 8.0)", Blocks);
    }

    /// <summary>The search for the cracks needs many values at once. Among the ice's colours it raised the registers of the whole shader,
    /// which every pixel on Medium pays for; before them it does not.</summary>
    [Fact]
    public void TheCracks_ComeBeforeTheColours()
    {
        string blocks = Blocks;
        int cracks = blocks.IndexOf("split = BbtsIceSplit(i.wp.xz, toEye, eyeDist);", StringComparison.Ordinal);
        Assert.True(cracks > 0 && cracks < blocks.IndexOf("float3 hill = BbtsIceHill(", StringComparison.Ordinal));
    }

    /// <summary>Where a point lies in its cell and when it flashes come from one hash. With the same factor in both, every point that is
    /// lit would stand at the same place of its cell: a raster.</summary>
    [Fact]
    public void AFrostPoint_LiesWhereItsFlashDoesNotTell()
    {
        string point = Body(Look, "float BbtsFrostPoint(", string.Empty);
        Assert.Contains("frac(h * 57.0 + ", point);
        Assert.Contains("frac(h * float3(377.3, 463.1, 521.9))", point);
        Assert.DoesNotContain("frac(h * 57.31)", point);
        Assert.Contains("float r = max(0.0035, 0.7 * px);", point); // never smaller than a pixel, or it flickers
    }

    /// <summary>The sparkle in an animal's crystal hide is meant to fill its texels, so it keeps the cells.</summary>
    [Fact]
    public void AHide_KeepsItsCells()
    {
        string model = Read("Shaders", "LitColor.shader");
        Assert.Contains("BbtsFrostGlint(", model);
        Assert.DoesNotContain("BbtsFrostPoint(", model);
    }
}
