// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Globalization;
using System.Text.RegularExpressions;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// Guards the look of falling water (#4715) on the shader's text, which cannot load here: its bright lines run DOWN the fall. They ran
/// across it twice over — the streaks' phase followed the height, and the water tile's own level bands showed through.
/// </summary>
public sealed class WaterfallLookTests
{
    private const string Number = @"[0-9]+\.[0-9]+";

    private static string Read(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Shaders", file)).Replace("\r\n", "\n");

    private static string Between(string text, string from, string to, int start = 0)
    {
        int a = text.IndexOf(from, start, StringComparison.Ordinal);
        Assert.True(a >= 0, $"not found: {from}");
        int b = text.IndexOf(to, a, StringComparison.Ordinal);
        Assert.True(b > a, $"not found after it: {to}");
        return text[a..b];
    }

    /// <summary>Every layer of strands, in the shared function and in the fallback pass's copy: at least five times as long as wide,
    /// moving down (the height and the time have the same sign), and never a wave over the height.</summary>
    [Theory]
    [InlineData("LookSurface.hlsl", "float2 BbtsWaterFall(", "\n}\n", 3)]
    [InlineData("BlockAtlasTransparent.shader", "// Waterfall flank: bright strands", "else\n", 1)]
    public void TheStrands_RunDownTheFall(string file, string from, string to, int layers)
    {
        string rule = Between(Read(file), from, to);
        Assert.DoesNotContain("sin(", rule);

        var found = Regex.Matches(rule, $@"Noise2?\(float2\(across \* (?<wide>{Number})[^,]*, (i\.)?wp\.y \* (?<high>{Number})[^;]*\+ t \* {Number}\)\)", RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(5));
        Assert.Equal(layers, found.Count);
        foreach (Match layer in found)
        {
            double wide = double.Parse(layer.Groups["wide"].Value, CultureInfo.InvariantCulture);
            double high = double.Parse(layer.Groups["high"].Value, CultureInfo.InvariantCulture);
            Assert.True(high * 5.0 <= wide, $"a strand of {file} is too short for its width: {layer.Value}");
        }
    }

    /// <summary>The game's pass takes the strands from the shared function, and a fall takes its tile's mean colour on every tier.</summary>
    [Fact]
    public void AFall_ShowsNeitherAWaveNorTheTilesBands()
    {
        string shader = Read("BlockAtlasTransparent.shader");
        string fall = Between(shader, "if (mode > 3.5)\n", "else\n");
        Assert.Contains("BbtsWaterFall(i.wp, N, Vw, eyeDist, t, _Sc_ScreenFx > 0.5)", fall);
        Assert.DoesNotContain("sin(", fall);

        Assert.Contains("bool falls = i.water.x > 3.5 && i.water.x < 4.5;", shader);
        Assert.Contains("if ((still || falls) && _Sc_Look2.x > 0.0", shader);
        Assert.Contains("falls || flank ? 1.0 : 0.85", shader);
    }

    /// <summary>#4722: the open side of standing water carries no mode from the mesher, so it kept the tile's picture, and the headlamp's
    /// light was worked out on it: a bright blue net at every step of a stream at night. A side is told by what the water branch takes
    /// for water, loses the picture on every tier, takes a lamp in the world's own water colour and has an edge like the surface it
    /// belongs to. Glass, a painted water tile and a diver's view keep their own rules.</summary>
    [Fact]
    public void TheOpenSideOfStandingWater_IsWater_NotTheTile()
    {
        string shader = Read("BlockAtlasTransparent.shader");
        Assert.Contains("bool flank = tex.a < 0.95 && abs(i.water.x) < 0.5 && i.mat.a < 0.125;", shader);
        Assert.Contains("bool still = flank || (i.water.x > 0.5 && i.water.x < 3.5 && (_Sc_ScreenFx > 0.5 || _Sc_Underwater.x < 0.5));", shader);

        string lit = Between(shader, "bool plainFlank = ", "col += lamps;");
        Assert.StartsWith("bool plainFlank = flank && _Sc_LookSea.y < 0.5;", lit, StringComparison.Ordinal);
        Assert.Contains("float3 lampSkin = plainFlank ? BbtsWaterDeep(waterHue)", lit);
        Assert.Contains("BbtsHeadlamps(i.wp, N, normalize(_WorldSpaceCameraPos - i.wp), lampSkin, lampSheen.xxx,", lit);
        Assert.Contains("BbtsFxLights(i.wp, N, lampSkin)", lit);
        Assert.DoesNotContain("N, albedo", lit);

        Assert.Contains("bool brink = plainFlank && abs(N.y) < 0.5 && !dive;", shader);
        string atlas = File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", "BlockTextureAtlas.cs"));
        Assert.Contains("inset = 0.001f;", atlas);
        Assert.Contains("1.0 - saturate((frac(i.uv.y * 32.0) - 0.032) / 0.936)", shader); // the atlas's own inset, 32 tiles a side
    }
}
