// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Globalization;
using System.IO;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The light on what is no block, from the box of cells (<see cref="FigureLightField"/>) to the shaders: both sides hold the
/// same numbers, the browser does not even hold the lookup, and nothing is lit twice.
/// </summary>
public sealed class FigureLightWiringTests
{
    private static string Shader(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Shaders", file));

    [Fact]
    public void TheShadersReadTheBox_InTheSizeItIsFilledIn()
    {
        string shared = Shader("FigureLight.hlsl");
        Assert.Contains($"#define BBTS_FIGURE_PEAK {Number(FigureLightField.Peak)}", shared);
        Assert.Contains(
            $"#define BBTS_FIGURE_BOX float3({Number(FigureLightField.SizeX)}, {Number(FigureLightField.SizeY)}, {Number(FigureLightField.SizeZ)})", shared);

        static string Number(float v) => v.ToString("0.0", CultureInfo.InvariantCulture);
    }

    [Fact]
    public void AFigureIsAsBright_AsTheGroundTheMesherLights()
    {
        string mesher = ClientTestPaths.ScriptPartsText("ChunkMesher");
        Assert.Contains($"const int LightRadius = {FigureLightField.Reach};", mesher);
        string natural = FigureLightField.NaturalLevel.ToString("0.0#", CultureInfo.InvariantCulture);
        Assert.Contains($"const float NaturalEmitterLevel = {natural}f;", mesher);
        Assert.Contains("ChunkMesher.StopsBlockLight(", ClientTestPaths.ScriptPartsText("FigureLight"));
    }

    /// <summary>A picture is taken at once. A round that is done by then must reach the textures first: the field holds its light
    /// already, so the next round would see no change and upload nothing.</summary>
    [Fact]
    public void APicture_LosesNoFinishedRound()
    {
        string script = ClientTestPaths.ScriptPartsText("FigureLight");
        string finish = script.Substring(script.IndexOf("private void Finish(", StringComparison.Ordinal));
        int taken = finish.IndexOf("TakeOver();", StringComparison.Ordinal), begun = finish.IndexOf("Begin(eye);", StringComparison.Ordinal);
        Assert.True(taken >= 0 && taken < begun, "Finish begins a new round before it has taken over the last one");
    }

    [Fact]
    public void TheBrowser_DoesNotHoldTheLookup()
    {
        string shared = Shader("FigureLight.hlsl");
        string guard = shared.Substring(shared.IndexOf("#if defined(TEXTURE3D)", StringComparison.Ordinal));
        guard = guard.Substring(0, guard.IndexOf('\n'));
        Assert.DoesNotContain("GLES", guard);
        Assert.DoesNotContain("WEBGPU", guard);

        // Low and Potato: the script publishes a box of strength 0, and every lookup hides behind that.
        string script = ClientTestPaths.ScriptPartsText("FigureLight");
        Assert.Contains("HighDetails.DesktopClass && FxKit.Preset >= QualityPreset.Medium", script);
        Assert.Contains("!LookProbe.FigureLightOff", script);
        Assert.Contains("Shader.SetGlobalVector(BoxId, Vector4.zero);", script);
    }

    [Theory]
    [InlineData("LitColor.shader")]
    [InlineData("CreatureCoat.shader")]
    [InlineData("CritterBody.shader")]
    [InlineData("CritterFine.shader")]
    [InlineData("PlantBody.shader")]
    public void EverythingThatIsNoBlock_AsksForItsPlace(string file)
        => Assert.Contains("#include \"FigureLight.hlsl\"", Shader(file));

    [Fact]
    public void NothingIsLitTwice()
    {
        // The previews take none of it, the hand asks at the eye. Furniture in the light of its room takes neither the lamps nor
        // the traced light, but the daylight of its place like everybody in there.
        string lit = Shader("LitColor.shader");
        Assert.Contains("BbtsFigureAt(lerp(i.wp + N * 0.2, _WorldSpaceCameraPos, held), saturate(_Sc_CoatSky.a))", lit);
        Assert.Contains("here.lamp * ((1.0 - 0.4 * held) * (1.0 - room))", lit);
        Assert.Contains("here.traced * ((1.0 - held) * (1.0 - room))", lit);
        Assert.Contains("(1.0 - BbtsCabin(p))", Shader("FigureLight.hlsl")); // a parked ship's cabin has its own bright fill
        Assert.Contains("1f - (LampsInTheFill * Mathf.Clamp01(fill))", ClientTestPaths.ScriptPartsText("FigureLight")); // so has a station
    }

    /// <summary>The daylight of its place goes for everything, however close it is: an exception near the eye would follow the player
    /// as a patch across doors and people, and leave the fur of an animal darker than its skin.</summary>
    [Fact]
    public void TheDaylightOfAPlace_KnowsNoDistance()
    {
        Assert.Contains("modelLight *= here.model;", Shader("LitColor.shader"));
        Assert.Contains("float held = atEye * (1.0 - _Beast);", Shader("LitColor.shader"));
        Assert.Contains("(_Sc_ModelLight > 0.0 ? _Sc_ModelLight : 1.0) * i.lamp.a;", Shader("CreatureCoat.shader"));
    }

    [Fact]
    public void TheRigAttachesIt()
        => Assert.Contains("AddComponent<FigureLight>().Follow(boot, cam, sky);", ClientTestPaths.ScriptPartsText("WorldRig"));
}
