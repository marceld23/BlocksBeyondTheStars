// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Globalization;
using System.Text.RegularExpressions;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The finer micro-fauna of desktop Medium and High, guarded as source text (scripts and shaders cannot load headless): the forms
/// and the shader speak of the same numbers, every kind has a form, and nothing of it reaches the other presets.
/// </summary>
public sealed class CritterFineWiringTests
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(5);

    private static string Shader(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Shaders", file));

    private static readonly string Fine = Shader("CritterFine.shader");
    private static readonly string Form = ClientTestPaths.ScriptPartsText("CritterFineForm");
    private static readonly string Bodies = ClientTestPaths.ScriptPartsText("CritterFineBodies");
    private static readonly string Glows = ClientTestPaths.ScriptPartsText("CritterGlows");
    private static readonly string View = ClientTestPaths.ScriptPartsText("MicroFaunaView");

    private static float Define(string name)
    {
        var m = Regex.Match(Fine, @"#define BBTS_" + name + @" (?<v>[\d.]+)", RegexOptions.ExplicitCapture, RegexTimeout);
        Assert.True(m.Success, name + " is not in the shader");
        return float.Parse(m.Groups["v"].Value, CultureInfo.InvariantCulture);
    }

    private static float Constant(string name)
    {
        var m = Regex.Match(Form, @"\b" + name + @" = (?<v>[\d.]+)f[,;]", RegexOptions.ExplicitCapture, RegexTimeout);
        Assert.True(m.Success, name + " is not on the table");
        return float.Parse(m.Groups["v"].Value, CultureInfo.InvariantCulture);
    }

    [Theory]
    [InlineData("Veins", "SKIN_VEINS")]
    [InlineData("Clear", "SKIN_CLEAR")]
    [InlineData("Rays", "SKIN_FIN")]
    [InlineData("Shell", "SKIN_SHELL")]
    [InlineData("Dots", "SKIN_DOTS")]
    [InlineData("Scales", "SKIN_SCALES")]
    [InlineData("Cracks", "SKIN_CRACKS")]
    [InlineData("EyeBead", "SKIN_EYE")]
    [InlineData("Core", "SKIN_CORE")]
    [InlineData("Fuzz", "SKIN_FUZZ")]
    [InlineData("Facet", "SKIN_FACET")]
    [InlineData("Bell", "SKIN_BELL")]
    [InlineData("Spots", "SKIN_SPOTS")]
    [InlineData("Wag", "MOVE_WAG")]
    [InlineData("Leg", "MOVE_LEG")]
    [InlineData("Kick", "MOVE_KICK")]
    [InlineData("Draw", "MOVE_BELL")]
    [InlineData("Hang", "MOVE_HANG")]
    [InlineData("Orbit", "MOVE_ORBIT")]
    [InlineData("Creep", "MOVE_CREEP")]
    [InlineData("Sidle", "MOVE_SIDLE")]
    public void TheTableAndTheShader_MeanTheSameNumber(string table, string shader) => Assert.Equal(Constant(table), Define(shader));

    [Fact]
    public void TheWingDrawings_StandInTheShadersOrder()
    {
        Assert.Equal(Define("SKIN_VEINS") + (float)WingPattern.Veins, Define("SKIN_VEINS"));
        Assert.Equal(Define("SKIN_VEINS") + (float)WingPattern.Eyes, Define("SKIN_EYES"));
        Assert.Equal(Define("SKIN_VEINS") + (float)WingPattern.Bands, Define("SKIN_BANDS"));
        Assert.Equal(Define("SKIN_VEINS") + (float)WingPattern.Specks, Define("SKIN_SPECKS"));
    }

    /// <summary>The other end of <c>CritterGait.Pack</c>, whose bits CritterGaitTests pins.</summary>
    [Fact]
    public void TheShader_ReadsTheGaitWhereItIsPacked()
    {
        Assert.Contains("(user & 1023u) / 1024.0", Fine);
        Assert.Contains("((user >> 10) & 63u) / 63.0", Fine);
        Assert.Contains("((user >> 16) & 255u) / 255.0", Fine);
        Assert.Contains("((unity_RendererUserValue >> 24) & 255u) / 127.0", Fine);
        Assert.Contains("_renderer.SetShaderUserValue(value);", ClientTestPaths.ScriptPartsText("CritterFineBody"));
    }

    [Fact]
    public void EveryBuildAndEveryLight_HasAForm()
    {
        // The last case of a switch is its default: the honey orb, the wisp.
        foreach (var build in Enum.GetValues<CritterBuild>().Where(b => b != CritterBuild.Orb))
        {
            Assert.Contains($"case CritterBuild.{build}: ", Bodies);
        }

        foreach (string light in MicroFaunaKinds.All.Where(k => k.Build == CritterBuild.None && k.Key != "wisp").Select(k => k.Key))
        {
            Assert.Contains($"case \"{light}\": ", Bodies);
        }

        Assert.Contains("default: Orb(f); break;", Bodies);
        Assert.Contains("default: Wisp(f); break;", Bodies);
    }

    [Fact]
    public void OnlyDesktopMediumAndHigh_DrawTheFineForms()
    {
        Assert.Contains("Wanted => !Off && HighDetails.DesktopClass && FxKit.Preset >= QualityPreset.Medium && Material() != null;", Bodies);
        string dress = View.Substring(View.IndexOf("private void Dress(Critter c)", StringComparison.Ordinal));
        dress = dress.Substring(0, dress.IndexOf("private static Mesh BodyMesh(", StringComparison.Ordinal));
        int gate = dress.IndexOf("if (CritterFineBodies.Wanted)", StringComparison.Ordinal), fine = dress.IndexOf("new CritterFineBody(", StringComparison.Ordinal);
        int boxes = dress.IndexOf("CritterBodies.Fill(BodyMesh(c)", StringComparison.Ordinal), sprite = dress.IndexOf("BuildQuad(c);", StringComparison.Ordinal);
        Assert.True(gate >= 0 && gate < fine && fine < boxes && boxes < sprite, "the boxes and the sprites must stay the way for everybody else");
        Assert.Equal(2, View.Split("new CritterFineBody").Length - 1); // the body and its Birth: made at one place
        Assert.Contains("case \"critters\": CritterFineBodies.Off = true; return true;", ClientTestPaths.ScriptPartsText("LookProbe"));
    }

    /// <summary>One material for all of them, one draw for all balls of light, and no variant of the shader.</summary>
    [Fact]
    public void ASwarm_CostsOneMoreDraw()
    {
        Assert.Single(Regex.Matches(Bodies + ClientTestPaths.ScriptPartsText("CritterFineBody"), @"new Material\(", RegexOptions.None, RegexTimeout));
        Assert.Single(Regex.Matches(Glows, @"Graphics\.\w+\(", RegexOptions.None, RegexTimeout));
        Assert.Single(Regex.Matches(View, @"CritterGlows\.Draw\(\);", RegexOptions.None, RegexTimeout));
        Assert.DoesNotContain("multi_compile", Fine);
        Assert.DoesNotContain("shader_feature", Fine);
    }

    /// <summary>The balls of light need the depth of the scene to end softly; without it there is none, never a square.</summary>
    [Fact]
    public void ABallOfLight_IsAddedAndSoft_OrNotThere()
    {
        Assert.Contains("Shader.GetGlobalFloat(LookIds.SoftParticles) < 0.5f", Glows);
        Assert.Contains("SetFloat(\"_Glow\", 2f)", Glows);
        Assert.Contains("SetFloat(\"_KeepSharp\", 0f)", Glows);
        Assert.Contains("CritterLamp.Level(_kind.Key, _clock, FxKit.ReduceFlashes)", ClientTestPaths.ScriptPartsText("CritterFineBody"));
    }

    /// <summary>The picture and the depth of a critter must stand in one pose.</summary>
    [Fact]
    public void BothPasses_MoveTheBodyAlike()
    {
        Assert.Contains("\"LightMode\" = \"UniversalForward\"", Fine);
        Assert.Contains("\"LightMode\" = \"DepthNormals\"", Fine);
        Assert.Equal(2, Fine.Split("BbtsFineMove(p, n, v.part, v.beat);").Length - 1);
    }
}
