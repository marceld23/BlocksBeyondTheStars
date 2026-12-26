// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Globalization;
using System.Text.RegularExpressions;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The forms of the natural materials (<see cref="SurfaceFormMaps"/>): what is worked out from a picture of raw height, that the
/// shader's tables fit the pictures, and that only the desktop's finer light loads and draws them.
/// </summary>
public sealed class SurfaceFormMapsTests
{
    private const int N = SurfaceFormMaps.Size;

    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(5);

    private static string Client(params string[] parts)
        => Path.Combine(new[] { ClientTestPaths.RepoRoot(), "client" }.Concat(parts).ToArray());

    private static string Read(string folder, string file) => File.ReadAllText(Client("Assets", "BlocksBeyondTheStars", folder, file));

    private static byte[][] Fill(byte[] height, float steepest)
    {
        var mips = SurfaceFormMaps.NewLayer();
        SurfaceFormMaps.Fill(height, steepest, mips, SurfaceFormMaps.NewRoom());
        return mips;
    }

    private static byte[] Picture(Func<int, int, double> height)
    {
        var h = new byte[SurfaceFormMaps.SourceBytes];
        for (int i = 0; i < h.Length; i++)
        {
            h[i] = (byte)Math.Round(height(i % N, i / N));
        }

        return h;
    }

    /// <summary>The rows of <c>BbtsFormOf</c>, by material: layer, steepest slope, tone, wall.</summary>
    private static float[][] ShaderRows()
    {
        string near = Read("Shaders", "NearSurface.hlsl");
        string table = near[near.IndexOf("BbtsFormOf[BBTS_FORM_KINDS] =", StringComparison.Ordinal)..];
        table = table[..table.IndexOf("};", StringComparison.Ordinal)];
        return Regex.Matches(table, @"float4\((?<row>[-0-9., ]+)\)", RegexOptions.ExplicitCapture, RegexTimeout)
            .Select(m => m.Groups["row"].Value.Split(',').Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray()).ToArray();
    }

    private static float[] ShaderSteps()
    {
        string line = Read("Shaders", "NearSurface.hlsl").Split('\n').Single(l => l.Contains("BbtsFormStep[BBTS_FORM_KINDS] =", StringComparison.Ordinal));
        return line[(line.IndexOf('{', StringComparison.Ordinal) + 1)..line.IndexOf('}', StringComparison.Ordinal)]
            .Split(',').Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray();
    }

    [Fact]
    public void ALevelPicture_HasNoForm_InAnyMip()
    {
        byte[][] mips = Fill(Picture((_, _) => 90), 10f);
        Assert.Equal(SurfaceFormMaps.MipCount, mips.Length);
        Assert.Equal(SurfaceFormMaps.TexelBytes, mips[^1].Length); // down to one texel
        foreach (byte[] mip in mips)
        {
            for (int at = 0; at < mip.Length; at += 4)
            {
                Assert.True(mip[at] == 128 && mip[at + 1] == 128 && mip[at + 2] == 128 && mip[at + 3] == 0);
            }
        }
    }

    [Fact]
    public void ARisingSide_TellsItsSlope_AlongItsOwnAxis()
    {
        // Up and down again over the 2 m: 1/255 of the height every texel, 256 texels a metre.
        const float slope = 256f / 255f;
        byte[] ridge = Picture((x, _) => x < N / 2 ? x : N - 1 - x);
        byte[] texel = Fill(ridge, 2f)[0];
        int up = ((40 * N) + 100) * 4, down = ((40 * N) + 400) * 4;
        Assert.Equal(128 + (127 * slope / 2f), texel[up], 1f);
        Assert.Equal(128 - (127 * slope / 2f), texel[down], 1f);
        Assert.Equal(128, texel[up + 1]);
        Assert.True(texel[((40 * N) + 250) * 4 + 2] > 200 && texel[(40 * N * 4) + 2] < 60); // the ridge is high, the valley low

        // The same picture turned: the first row of the file is the lowest, so v rises with the rows.
        byte[] turned = Fill(Picture((_, y) => y < N / 2 ? y : N - 1 - y), 2f)[0];
        Assert.Equal(texel[up], turned[((100 * N) + 40) * 4 + 1]);
        Assert.Equal(128, turned[((100 * N) + 40) * 4]);
    }

    [Fact]
    public void TheFormRunsOnOverItsBorder()
    {
        // Moved over its border the picture gives the same form, moved as far: no texel knows that it lies on an edge.
        static double Wave(int x, int y) => 128 + (60 * Math.Sin(2 * Math.PI * (x + y) / N)) + (((x * 7) + (y * 13)) % 16);
        byte[] texel = Fill(Picture(Wave), 9f)[0];
        byte[] moved = Fill(Picture((x, y) => Wave((x + 200) % N, (y + 77) % N)), 9f)[0];
        for (int y = 0; y < N; y++)
        {
            for (int x = 0; x < N; x++)
            {
                int here = ((y * N) + x) * 4, there = ((((y + 77) % N) * N) + ((x + 200) % N)) * 4;
                Assert.True(moved.AsSpan(here, 4).SequenceEqual(texel.AsSpan(there, 4)), $"{x}, {y}");
            }
        }
    }

    [Fact]
    public void ACliffSteeperThanTheScale_KeepsItsDirection()
    {
        // Roofs of 14 steps a texel along x + 2y; the texel lies in the middle of a rising side.
        byte[] texel = Fill(Picture((x, y) => 14 * Math.Min((x + (2 * y)) % 32, 32 - ((x + (2 * y)) % 32))), 1f)[0];
        const int at = ((16 * N) + 8) * 4;
        double u = (texel[at] - 128) / 127.0, v = (texel[at + 1] - 128) / 127.0;
        Assert.InRange(Math.Sqrt((u * u) + (v * v)), 0.97, 1.02);
        Assert.InRange(v / u, 1.95, 2.05);
    }

    /// <summary>Far out the slopes are gone, but not forgotten: the roughness of the whole stays, and the shader widens the sun's glint by
    /// what the slopes no longer show.</summary>
    [Fact]
    public void Afar_TheFormIsLevel_AndItsRoughnessStays()
    {
        byte[][] mips = Fill(Picture((x, y) => 128 + (90 * Math.Sin(2 * Math.PI * x / 16) * Math.Sin(2 * Math.PI * y / 16))), 40f);
        byte[] last = mips[^1];
        Assert.InRange(last[0], 127, 129);
        Assert.InRange(last[1], 127, 129);
        Assert.InRange(last[2], 127, 129);

        double square = 0;
        for (int i = 0; i < mips[0].Length; i += 4)
        {
            double u = (mips[0][i] - 128) / 127.0, v = (mips[0][i + 1] - 128) / 127.0;
            square += (u * u) + (v * v);
        }

        Assert.Equal(255 * Math.Sqrt(square / (N * N)), last[3], 1.5);
    }

    [Fact]
    public void AFileOfAnotherLength_IsRefused()
        => Assert.Throws<ArgumentException>(() => SurfaceFormMaps.Fill(new byte[100], 1f, SurfaceFormMaps.NewLayer(), SurfaceFormMaps.NewRoom()));

    /// <summary>The scale of a layer fits its picture: only the steepest few thousandths are cut, and what is left uses the code.</summary>
    [Fact]
    public void EveryShippedForm_FitsTheScaleOfItsLayer()
    {
        Assert.Equal(SurfaceFormMaps.Names.Length, SurfaceFormMaps.Steepest.Length);
        for (int layer = 0; layer < SurfaceFormMaps.Names.Length; layer++)
        {
            string name = SurfaceFormMaps.Names[layer];
            byte[][] mips = Fill(File.ReadAllBytes(Client("SurfaceForms", $"form_{name}.bytes")), SurfaceFormMaps.Steepest[layer]);
            int cut = Enumerable.Range(0, N * N).Count(i => mips[0][(i * 4) + 3] == 255);
            Assert.True(cut < 0.015 * N * N, $"{name}: {cut} texels are steeper than the scale");
            Assert.InRange(mips[^1][3], 25, 110);
            Assert.InRange(mips[^1][2], 127, 129); // its own mean height: the tone it gives has a mean of 0
        }
    }

    [Theory]
    [InlineData(NearSurface.Sand, "sand")]
    [InlineData(NearSurface.Soil, "earth")]
    [InlineData(NearSurface.Rock, "rock")]
    [InlineData(NearSurface.Snow, "snow")]
    [InlineData(NearSurface.Bark, "bark")]
    [InlineData(NearSurface.SmoothBark, "bark")]
    [InlineData(NearSurface.Plank, "wood")]
    [InlineData(NearSurface.Ore, "coarse_rock")]
    [InlineData(NearSurface.Turf, "earth")]
    [InlineData(NearSurface.Ice, "ice")]
    [InlineData(NearSurface.Crystal, "crystal")]
    [InlineData(NearSurface.LayeredRock, "layered_rock")]
    [InlineData(NearSurface.CoarseRock, "coarse_rock")]
    public void TheShader_GivesEachMaterialItsPicture_AtASaneHeight(NearSurface surface, string form)
    {
        float[] row = ShaderRows()[(int)surface];
        Assert.Equal(form, SurfaceFormMaps.Names[(int)row[0]]);
        Assert.InRange(row[1] / SurfaceFormMaps.Steepest[(int)row[0]], 0.008, 0.10); // the full height in metres: under a tenth of a block
        Assert.InRange(row[3], 0.15, 1.0); // what is left on a wall: sand and snow keep a trace
    }

    [Fact]
    public void TheTables_HaveARowForEveryMaterial()
    {
        int materials = Enum.GetValues<NearSurface>().Length;
        Assert.Contains($"#define BBTS_FORM_KINDS {materials}\n", Read("Shaders", "NearSurface.hlsl"));
        Assert.Equal(materials, ShaderRows().Length);
        Assert.Equal(materials, ShaderSteps().Length);
        Assert.All(ShaderSteps(), step => Assert.InRange(step, 0f, 0.9f));
        Assert.Equal(0f, ShaderSteps()[(int)NearSurface.Ore]); // the grains are how one finds an ore
        Assert.Equal(0f, ShaderSteps()[(int)NearSurface.Turf]);

        // On a wall sand and snow keep a trace: the wind laid their ripples on the ground, and a ripple's steep side faces down there.
        Assert.Equal(0.2f, ShaderRows()[(int)NearSurface.Sand][3]);
        Assert.Equal(0.25f, ShaderRows()[(int)NearSurface.Snow][3]);
    }

    [Fact]
    public void TheShader_ReadsTheHeightAsItWasWritten()
    {
        string near = Read("Shaders", "NearSurface.hlsl");
        Assert.Contains("f.xyz = (f.xyz - 128.0 / 255.0) * float3(255.0 / 127.0, 255.0 / 127.0, 1.0 / 0.75);", near);
        Assert.Equal(128, SurfaceFormMaps.Level);
        Assert.Equal(0.75f, SurfaceFormMaps.HeightShare);
        Assert.Contains("p * 0.5, layer, dx * 0.5, dy * 0.5)", near);
        Assert.Equal(2f, SurfaceFormMaps.Metres);
    }

    /// <summary>A picture of 2 m seen again and again is a tiled floor: areas show it from other places, and layers keep their height.</summary>
    [Fact]
    public void ThePicture_IsNotSeenRepeating_AndRunsOutAfar()
    {
        string near = Read("Shaders", "NearSurface.hlsl");
        Assert.Contains("BbtsFormFree(p, of.x, dx, dy, float2(1.0, layered && !top ? 0.0 : 1.0), slow.x)", near);
        Assert.Contains("return _Sc_LookNearFine > 0.5 ? 1.0 - smoothstep(12.0, 30.0, eyeDist) : 1.0 - smoothstep(8.0, 14.0, eyeDist);", near);
        Assert.Contains("float r2 = rough * rough + nearLost;", Read("Shaders", "BlockAtlas.shader"));
    }

    /// <summary>The parallax is taken from the painted tile's light and dark. Where these step back it has to go with them, or two
    /// patterns at two depths slide over each other.</summary>
    [Fact]
    public void WhereTheFormStands_ThePaintedPatternStepsBack_AndItsParallaxToo()
    {
        string shader = Read("Shaders", "BlockAtlas.shader");
        Assert.Contains("formStep = formShown * saturate(_Sc_LookNear.x) * BbtsFormStep[(int)kind] * card.a;", shader);
        Assert.Contains("float relief = i.skyl.z * (1.0 - soft) * (1.0 - formStep);", shader);
        Assert.Contains("texel.rgb = BbtsFormTile(texel.rgb, meanRgb, formStep);", shader);
    }

    [Theory]
    [InlineData("stone", 255)]
    [InlineData("sand", 255)]
    [InlineData("moss_stone", 76)]
    [InlineData("bedrock", 76)]
    [InlineData("tainted_soil", 0)]
    [InlineData("face_grass_side", 0)]
    public void ATileThatTellsItsBlockByASecondColour_KeepsMostOfItsPicture(string key, int code)
        => Assert.Equal(code, NearSurfaceRules.StepBackCode(key));

    [Fact]
    public void OnlyTheFinerLight_LoadsTheForms_AndGivesThemBack()
    {
        string look = Read("Scripts", "GameLook.Near.cs");
        Assert.Contains("SurfaceForms.Keep(FineLight);", look); // desktop class, Medium and up
        Assert.Contains("SurfaceForms.Shown ? Styled(1.25f, 1f, 0.25f) : 0f,", look); // none there: no form, no error, the painted tile

        string forms = Read("Scripts", "SurfaceForms.cs");
        Assert.Contains("if (!wanted || _missing)\n            {\n                Release();", forms);
        Assert.Equal(1, Regex.Count(forms, "LogWarning", RegexOptions.None, RegexTimeout));
        Assert.Contains("_array.Apply(false, true);", forms); // no second copy in main memory
        Assert.Contains("case \"surfaceforms\": SurfaceForms.Off = true; return true;", Read("Scripts", "LookProbe.cs"));

        // The short version of Low and Potato, and the browser's, must not even ask for the array.
        Assert.Contains("BBTS_FINE_SWITCH(float4, _Sc_LookNear);", Read("Shaders", "NearSurface.hlsl"));
    }
}
