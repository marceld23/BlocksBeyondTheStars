// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.IO;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The shade under the real-time indirect light (#4371): the traced light alone left a forest floor at about a quarter of
/// its former light, so the block shader's flat fills keep a share under it and the traced light gets only part of the
/// mesher's edge shade. The numbers, and the chain that carries them to the shader and to the eye adaptation.
/// </summary>
public sealed class IndirectLightShadeTests
{
    private static string Read(string folder, string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", folder, file));

    [Fact]
    public void TheFillsKeepAShare_AndTheTracedLightStaysTheMainLight()
    {
        Assert.InRange(IndirectLightRules.ClassicFillShare, 0.15f, 0.5f);
        Assert.InRange(IndirectLightRules.OpenDayFillShare, IndirectLightRules.ClassicFillShare, 0.5f);
        Assert.InRange(IndirectLightRules.EdgeShadeSpare, 0.25f, 0.75f);
    }

    [Fact]
    public void TheShadeIsLighter_OnlyByDayUnderTheOpenSky()
    {
        Assert.Equal(IndirectLightRules.OpenDayFillShare, Share(sunHeight: 1f), 4);
        Assert.Equal(IndirectLightRules.OpenDayFillShare, Share(sunHeight: 0.6f), 4);

        // The night and the evening keep the deep shade.
        Assert.Equal(IndirectLightRules.ClassicFillShare, Share(sunHeight: -1f), 4);
        Assert.Equal(IndirectLightRules.ClassicFillShare, Share(sunHeight: 0f), 4);
        Assert.Equal(IndirectLightRules.ClassicFillShare, Share(sunHeight: 0.2f), 4);

        // So do rooms with a fill of their own and caves, at noon too.
        Assert.Equal(IndirectLightRules.ClassicFillShare, Share(sunHeight: 1f, interiorFill: 1f), 4);
        Assert.Equal(IndirectLightRules.ClassicFillShare, Share(sunHeight: 1f, underground: 1f), 4);

        static float Share(float sunHeight, float interiorFill = 0f, float underground = 0f)
            => IndirectLightRules.FillShare(IndirectLightRules.OpenDay(sunHeight, interiorFill, underground));
    }

    [Fact]
    public void TheShadesDay_ReachesTheLight()
        => Assert.Contains("IndirectLight.SetOpenDay(spaceSky ? 0f : IndirectLightRules.OpenDay(", Read("Scripts", "Sky.cs"));

    [Fact]
    public void TheInteriorFill_CountsInFullWithoutTheTracedLight_AndByItsShareWithIt()
    {
        Assert.Equal(1f, IndirectLightRules.InteriorFillShare(tracedLight: false));
        Assert.Equal(IndirectLightRules.ClassicFillShare, IndirectLightRules.InteriorFillShare(tracedLight: true));
        Assert.Contains(
            "0.6f * IndirectLightRules.InteriorFillShare(IndirectLight.Active)", Read("Scripts", "AtmosphereProbe.cs"));
    }

    [Fact]
    public void TheShares_ReachTheBlockShader()
    {
        Assert.Contains(
            "new Vector4(1f, BakedBlockLightShare, IndirectLightRules.FillShare(_openDay), IndirectLightRules.EdgeShadeSpare)",
            Read("Scripts", "IndirectLight.cs"));

        string shader = Read("Shaders", "BlockAtlas.shader");
        Assert.Contains("giKeep = lerp(1.0, saturate(_Sc_IndirectLight.z), giShare);", shader);
        Assert.Contains("* (giShare * lerp(faceAo, 1.0, saturate(_Sc_IndirectLight.w)) / max(faceAo, 0.05));", shader);
        // Without the keyword (every other tier, every camera without the light) the fill stays whole: a product
        // with 1 is exact, the classic picture to the bit.
        Assert.Contains("float giKeep = 1.0;", shader);
    }

    [Fact]
    public void TheRaysSky_TakesTheShadesHueByDay_AndKeepsItsOwnAtNight()
    {
        Assert.Equal(0f, IndirectLightRules.ShadeHueShare(0f));
        Assert.Equal(IndirectLightRules.ShadeHueMost, IndirectLightRules.ShadeHueShare(0.35f), 4);
        Assert.Equal(IndirectLightRules.ShadeHueMost, IndirectLightRules.ShadeHueShare(1f), 4);
        Assert.True(IndirectLightRules.ShadeHueShare(0.1f) < IndirectLightRules.ShadeHueShare(0.2f));

        // The bounce keeps a part of its own colour: a red wall still shows on the sand before it.
        // Nor does the shade take the ground's own hue away: golden sand stays golden brown in it, not grey.
        Assert.InRange(IndirectLightRules.ShadeLean, 0.3f, 0.5f);
        Assert.InRange(IndirectLightRules.ShadeHueMost, 0.2f, 0.5f);
        string shader = Read("Shaders", "BlockAtlas.shader");
        Assert.Contains("BbtsOpenShade(giLight, BbtsShadeOn(albedo, BbtsShadeLight(gN)), giCool);", shader);
        Assert.Contains("(1.0 - 0.85 * smoothstep(0.02, 0.20, ndl) * sunOpen * shadow)", shader); // a face in the sun is no shade, however low the sun
    }

    [Fact]
    public void MeltShinesStronger_CrystalsOnlyAwayFromTheDay_LampsAsTheyLook()
    {
        Assert.Equal(IndirectLightRules.MeltRayGain, IndirectLightRules.RayGain(melt: true, natural: false, day: 1f));
        Assert.Equal(IndirectLightRules.MeltRayGain, IndirectLightRules.RayGain(melt: true, natural: false, day: 0f));
        Assert.Equal(IndirectLightRules.NaturalRayGain, IndirectLightRules.RayGain(melt: false, natural: true, day: 0f));
        Assert.Equal(1f, IndirectLightRules.RayGain(melt: false, natural: true, day: 1f), 4);
        Assert.Equal(1f, IndirectLightRules.RayGain(melt: false, natural: false, day: 0f));

        // More of the baked light of small lights stays than of melt's, but not all of it: the rays bring a part.
        Assert.InRange(IndirectLightRules.NaturalNightShare, 0.65f, 0.80f);
    }

    [Fact]
    public void TheDayOutshinesCrystals_UntilTheSunHasSet_NotUnderRock()
    {
        Assert.Equal(1f, Day(byDay: 1f, sunHeight: 1f), 4);
        Assert.Equal(1f, Day(byDay: 0.88f, sunHeight: 0.18f), 4); // the golden evening, where the open day has ended already
        Assert.Equal(1f, Day(byDay: 0f, sunHeight: 0.5f), 4);     // noon on a world without air
        Assert.Equal(0f, Day(byDay: 0f, sunHeight: -0.3f), 4);
        Assert.InRange(Day(byDay: 0f, sunHeight: -0.1f), 0.3f, 0.7f);

        Assert.Equal(0f, Day(byDay: 1f, sunHeight: 1f, underground: 1f), 4);
        Assert.Equal(0f, Day(byDay: 1f, sunHeight: 1f, outdoors: 0f), 4);

        // The shader's own rule for the baked light of the same crystals.
        string air = Read("Shaders", "AtmosphereCommon.hlsl");
        Assert.Contains("return max(_Sc_LookDay.x, smoothstep(-0.22, 0.02, _Sc_LookSunDir.y)) * _Sc_LookDay.y;", air);

        static float Day(float byDay, float sunHeight, float outdoors = 1f, float underground = 0f)
            => IndirectLightRules.GlowDay(byDay, sunHeight, outdoors, underground);
    }

    [Fact]
    public void ThePlaceOfTheCrystals_ReachesTheLight()
        => Assert.Contains("IndirectLight.SetGlowPlace(", Read("Scripts", "Sky.GlowHaze.cs"));

    [Fact]
    public void WhatAPlayerPainted_KeepsItsColour_InTheCoolShade()
        => Assert.Contains("(0.16 * giCool * natural * held * faceAo);", Read("Shaders", "BlockAtlas.shader"));

    [Fact]
    public void TheCrystalsGain_FollowsTheDayInSteps()
    {
        Assert.Equal(0f, IndirectLightRules.RayDay(0f));
        Assert.Equal(1f, IndirectLightRules.RayDay(1f));
        Assert.Equal(IndirectLightRules.RayDay(0.50f), IndirectLightRules.RayDay(0.52f)); // no new table for every frame of a dawn
        for (int i = 0; i <= 100; i++)
        {
            float steps = IndirectLightRules.RayDay(i / 100f) * IndirectLightRules.RayDaySteps;
            Assert.Equal((float)System.Math.Round(steps), steps, 4);
        }
    }

    [Fact]
    public void TheLookOfTheTracedLight_IsPublished_AndTheRenderSettingsAreGivenBack()
    {
        string light = Read("Scripts", "IndirectLight.cs");
        Assert.Contains("PublishLook(active);", light);

        string guard = Read("Scripts", "IndirectLight.Guard.cs"); // #4671: the camera hooks have a file of their own
        Assert.Contains("RenderPipelineManager.endCameraRendering += OnEndCamera;", guard);
        Assert.Contains("if (wanted)\n            {\n                LendShadeHue();", guard); // the lit gameplay camera alone

        string look = Read("Scripts", "IndirectLight.Look.cs");
        Assert.Contains("RenderSettings.ambientLight = _ownAmbient;", look);

        string shader = Read("Shaders", "BlockAtlas.shader");
        Assert.Contains("float4 _Sc_IndirectLight2;", shader);
        Assert.Contains("if (_Sc_IndirectLight2.x > 0.0)", shader); // 0 = the traced light as it comes
        Assert.Contains("if (_Sc_IndirectLight2.z > 0.0)", shader);
    }

    [Fact]
    public void TheEdgeLightInOnePart_IsStillThere_ForEveryTierWithoutTheFinerLight()
    {
        string shader = Read("Shaders", "BlockAtlas.shader");
        Assert.Contains("if (_Sc_LookEdge.x > 0.5)", shader);
        Assert.Contains("col += BbtsEdgeLight(add + addSky, col, albedo, (ice ? 0.5 : 1.0));", shader);
        Assert.Contains(
            "FineLight => HighDetails.DesktopClass && FxKit.Preset >= QualityPreset.Medium;", Read("Scripts", "GameLook.Light.cs"));

        // The other particles share the glows' shader and keep their blend.
        string particles = Read("Shaders", "ParticleAlpha.shader");
        Assert.Contains("_SrcBlend (\"Source blend\", Float) = 5", particles);
        Assert.Contains("_DstBlend (\"Destination blend\", Float) = 10", particles);
    }
}
