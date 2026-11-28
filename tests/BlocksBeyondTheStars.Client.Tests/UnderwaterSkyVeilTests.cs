// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4089: under water the murk also lies over the open sky — where no chunk was streamed (the floor of a deep
/// trench, the surface above a deep diver) the sky colour and the stars showed instead of deep water. The rule
/// (<see cref="UnderwaterView.SkyCover"/>), its gate (<see cref="UnderwaterView.SkyVeilAmount"/>: never under a space sky)
/// and the wiring into the atmosphere dome and the sky objects.</summary>
public sealed class UnderwaterSkyVeilTests
{
    // The report's world: tundra air 0.533 → the murk is complete at ~17.2 m, it starts at 0.5 m under water.
    private const float Start = 0.5f;
    private const float End = 17.2f;

    [Theory]
    [InlineData(-1f)]
    [InlineData(0f)]
    [InlineData(0.5f)]
    [InlineData(1f)]
    public void AboveWater_TheSkyIsUntouched(float dirY)
        => Assert.Equal(0f, UnderwaterView.SkyCover(0f, 0f, Start, End, 1f, dirY));

    [Theory]
    [InlineData(-1f)]   // straight down into the trench: the report
    [InlineData(-0.3f)]
    [InlineData(0f)]    // flat: never reaches the surface
    public void LookingDownOrFlat_TheMurkHidesTheSky_EvenJustUnderTheSurface(float dirY)
        => Assert.Equal(1f, UnderwaterView.SkyCover(1f, 1f, Start, End, 1f, dirY));

    [Fact]
    public void FromShallowWater_TheSkyStillShowsThroughTheSurfaceOverhead()
    {
        float cover = UnderwaterView.SkyCover(1f, 2f, Start, End, 1f, 1f);
        Assert.InRange(cover, 0.05f, 0.15f); // 1.5 m of the 16.7 m haze range
    }

    [Fact]
    public void DeepDown_TheSurfaceOverheadIsMurkToo()
        => Assert.Equal(1f, UnderwaterView.SkyCover(1f, 43f, Start, End, 1f, 1f)); // the report's depth: y 27 under a sea at 70

    [Fact]
    public void AFlatterRay_CrossesMoreWater_AndIsHiddenMore()
    {
        float steep = UnderwaterView.SkyCover(1f, 4f, Start, End, 1f, 0.9f);
        float mid = UnderwaterView.SkyCover(1f, 4f, Start, End, 1f, 0.5f);
        float flat = UnderwaterView.SkyCover(1f, 4f, Start, End, 1f, 0.2f);
        Assert.True(steep < mid && mid < flat, $"{steep} < {mid} < {flat}");
        Assert.Equal(1f, flat); // 20 m of water: past the murk's far edge
    }

    [Fact]
    public void TheVeilEasesInWithTheDive_AndKeepsTheHazesCeiling()
    {
        Assert.Equal(0.5f, UnderwaterView.SkyCover(0.5f, 10f, Start, End, 1f, -1f), 4);
        Assert.Equal(0.25f, UnderwaterView.SkyCover(1f, 10f, Start, End, 0.25f, -1f), 4);
    }

    [Fact]
    public void OnAPlanetWithASky_TheVeilFollowsTheDive()
    {
        Assert.Equal(0f, UnderwaterView.SkyVeilAmount(0f, false, false, false, false));
        Assert.Equal(0.4f, UnderwaterView.SkyVeilAmount(0.4f, false, false, false, false));
        Assert.Equal(1f, UnderwaterView.SkyVeilAmount(1f, false, false, false, false));
    }

    [Theory]
    [InlineData(true, false, false, false)]  // the flight view
    [InlineData(false, true, false, false)]  // inside a station — digging "down" there keeps the stars
    [InlineData(false, false, true, false)]  // an airless body (space sky)
    [InlineData(false, false, false, true)]  // on foot in space
    public void UnderASpaceSky_TheStarsStay(bool spaceView, bool inStation, bool spaceSky, bool onFootInSpace)
        => Assert.Equal(0f, UnderwaterView.SkyVeilAmount(1f, spaceView, inStation, spaceSky, onFootInSpace));

    [Fact]
    public void TheAtmosphereDome_EvaluatesTheSameFormula_AndTheHazeColour()
    {
        string shader = Read("Shaders", "Atmosphere.shader");
        Assert.Contains("#include \"AtmosphereCommon.hlsl\"", shader);
        Assert.Contains("float4 _Sc_UnderwaterSky;", shader);
        Assert.Contains("if (d.y > 1.0e-4)", shader); // UnderwaterView.MinUpward
        Assert.Contains("float toSurface = max(0.0, _Sc_UnderwaterSky.y) / d.y;", shader);
        Assert.Contains("haze = saturate((toSurface - _Sc_Fog.x) / max(1.0, _Sc_Fog.y - _Sc_Fog.x));", shader);
        Assert.Contains("return saturate(_Sc_UnderwaterSky.x) * saturate(_Sc_Fog.z) * haze;", shader);
        Assert.Contains("float3 murk = BbtsHazeColor(_WorldSpaceCameraPos + d * _Sc_Fog.y);", shader);
        Assert.Equal(1.0e-4f, UnderwaterView.MinUpward);
    }

    [Fact]
    public void TheSky_PublishesTheVeil_AndSwitchesItOffUnderASpaceSky()
    {
        string mist = Read("Scripts", "Sky.Mist.cs");
        Assert.Contains("UnderwaterSky = UnderwaterView.SkyVeilAmount(_submerged, spaceView, station, spaceSky, onFootInSpace);", mist);
        Assert.Contains("Shader.SetGlobalVector(UnderwaterSkyId, new Vector4(UnderwaterSky, _waterDepth, 0f, 0f));", mist);
        Assert.Contains("PublishSkyVeil(true, 0f, 1f, 0f);", mist); // the no-fog branch: flight view, station, airless body
        Assert.Contains("PublishSkyVeil(spaceSky, fogStart, far, maxHaze);", mist);
        Assert.Contains("Shader.PropertyToID(\"_Sc_UnderwaterSky\")", mist);
    }

    [Theory]
    [InlineData("Starfield.cs", "float underwater = 1f - Sky.UnderwaterSky;")]
    [InlineData("SkyBodiesView.cs", "bool up = dir.y > -0.04f && Sky.UnderwaterSkyCover(dir.y) < 0.5f;")]
    [InlineData("Clouds.cs", "opacity *= 1f - Sky.UnderwaterSkyCover(0.5f);")]
    [InlineData("AuroraView.cs", "c.a *= 1f - Sky.UnderwaterSkyCover(")]
    [InlineData("RingBand.cs", "col.a *= 1f - Sky.UnderwaterSkyCover(0.5f);")]
    [InlineData("ShootingStars.cs", "Sky.UnderwaterSkyCover(1f) > 0.5f")]
    public void TheSkyObjectsTheDomeCannotCover_FadeWithTheVeil(string script, string line)
        => Assert.Contains(line, Read("Scripts", script));

    private static string Read(string folder, string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", folder, file));
}
