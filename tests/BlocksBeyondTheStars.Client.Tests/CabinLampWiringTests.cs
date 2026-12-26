// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// Source guards for the lamps of a parked ship's cabin and the light line at the foot of its walls (docs/developer/LOOK.md §15): Medium and High
/// on a desktop alone, each with its measurement switch, and the former light word for word where they are off.
/// </summary>
public sealed class CabinLampWiringTests
{
    private static string Read(string folder, string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", folder, file));

    /// <summary>Low, Potato and both kinds of browser tab compile neither the lamps' lists nor the loops over them.</summary>
    [Fact]
    public void TheLamps_AreOnlyInTheLongVersionOfTheShaders()
    {
        string file = Read("Shaders", "CabinLamps.hlsl");
        int gate = file.IndexOf("#if !defined(SHADER_API_GLES3) && !defined(SHADER_API_WEBGPU) && !defined(BBTS_PLAIN_BLOCKS)", StringComparison.Ordinal);
        Assert.True(gate > 0);
        Assert.InRange(file.IndexOf("BBTS_FINE_SWITCH(float4, _Sc_CabinLamps);", StringComparison.Ordinal), 0, gate);
        foreach (string part in new[] { "float4 _Sc_CabinLampPos[8];", "float4 _Sc_CabinLampCol[8];", "BbtsCabinLit BbtsCabinLamps(", "float3 BbtsCabinMirror(" })
        {
            Assert.True(file.IndexOf(part, StringComparison.Ordinal) > gate, part);
        }

        Assert.Equal(8, Core.CabinLampRules.Most);
    }

    [Theory]
    [InlineData("BlockAtlas.shader")]
    [InlineData("LitColor.shader")]
    public void BlocksAndModels_TakeTheSameLamps(string shader)
    {
        string text = Read("Shaders", shader);
        Assert.Contains("#include \"CabinLamps.hlsl\"", text);
        Assert.Contains("#if defined(BBTS_CABIN_LAMPS)", text);
        Assert.Contains("BbtsCabinLamps(i.wp, ", text);
    }

    /// <summary>In a doorway the former light and the lamps cross-fade, inside only one of the two is worked out, and the soft limits for
    /// pale furniture and for the lamps' own faces see the new light too.</summary>
    [Theory]
    [InlineData("realLamps = _Sc_CabinLamps.x > 0.5 ? cabin : 0.0;")]
    [InlineData("if (realLamps < 0.999)")]
    [InlineData("bl *= 1.0 - realLamps;")]
    [InlineData("if (realLamps > 0.0)")]
    [InlineData("if (cabin * _Sc_CabinLamps.z > 0.001 && ")]
    [InlineData("bl += 0.5 * onIt;")]
    public void TheFormerLight_StepsAside(string line)
        => Assert.Contains(line, Read("Shaders", "BlockAtlas.shader"));

    [Fact]
    public void TheSoftLimits_ComeAfterTheLamps()
    {
        string shader = Read("Shaders", "BlockAtlas.shader");
        int lamps = shader.IndexOf("bl += 0.5 * onIt;", StringComparison.Ordinal);
        Assert.True(lamps > 0);
        Assert.True(shader.IndexOf("col *= BbtsPaleIndoors(albedo, onFace, underRoof);", StringComparison.Ordinal) > lamps);
        Assert.True(shader.IndexOf("col = BbtsLookCabinLimit(col, i.mat.a, bl, sky", StringComparison.Ordinal) > lamps);
    }

    [Theory]
    [InlineData("LookProbe.cs", "case \"cabinlamps\": CabinLamps.LampsOff = true; return true;")]
    [InlineData("LookProbe.cs", "case \"cabinstrips\": CabinLamps.StripsOff = true; return true;")]
    [InlineData("CabinLamps.cs", "if (GameLook.FineLight && !(LampsOff && StripsOff)")]
    [InlineData("CabinLamps.cs", "int count = LampsOff ? 0 : CabinLampRules.Nearest(")]
    [InlineData("CabinLamps.cs", "int deck = StripsOff ? -1 : DeckUnder(ship, eye.y);")]
    [InlineData("WorldRig.cs", "root.AddComponent<CabinLamps>().Game = boot;")]
    public void EachPart_HasItsTierAndItsSwitch(string file, string line)
        => Assert.Contains(line, Read("Scripts", file));

    /// <summary>An editor preview that is open aboard a ship shows its block in the preview's own light.</summary>
    [Fact]
    public void APreview_StandsInNoCabin()
    {
        string preview = Read("Scripts", "LookPreviewLight.cs");
        Assert.Contains("Shader.SetGlobalVector(CabinLampsId, Vector4.zero);", preview);
        int kept = preview.IndexOf("VectorIds =", StringComparison.Ordinal);
        Assert.Contains("CabinLampsId", preview.Substring(kept, preview.IndexOf("};", kept, StringComparison.Ordinal) - kept));
    }
}
