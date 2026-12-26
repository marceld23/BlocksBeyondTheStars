// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// Source guards for the clear shallows (LOOK.md §11): a shader and a component that needs Unity cannot load here. What they
/// hold is where the shallows run and what keeps its former picture beside them.
/// </summary>
public sealed class WaterShallowsWiringTests
{
    private static string Read(string folder, string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", folder, file));

    private static string Water => Read("Shaders", "BlockAtlasTransparent.shader");

    /// <summary>The browser offers neither Medium nor High; the device class is a second guard, and its shaders leave the shallows
    /// out altogether. The switch travels with the water's look, which is published every frame.</summary>
    [Fact]
    public void TheSwitch_TravelsWithTheWatersLook_AndTheBrowserKeepsThePlainRule()
    {
        string sky = Read("Scripts", "Sky.Look.cs");
        Assert.Contains("float clearShallows = HighDetails.DesktopClass && !LookProbe.ShallowsOff ? 1f : 0f;", sky);
        Assert.Contains("Mathf.Clamp(GameLook.WaterGlitterNow, 0f, 3f), clearShallows));", sky);
        Assert.Contains("#include \"WaterShallows.hlsl\"", Water);
        Assert.Contains("#if !defined(SHADER_API_GLES3) && !defined(SHADER_API_WEBGPU)\n#define BBTS_CLEAR_SHALLOWS 1",
            Read("Shaders", "WaterShallows.hlsl").Replace("\r\n", "\n")); // not even compiled in a browser
    }

    /// <summary>Gas, Ressaw and the red fluid have branches of their own; what else lands in this one without a water mode keeps its
    /// picture. A painted tile must stay readable, and the side of a body of water has no bed under it.</summary>
    [Fact]
    public void OnlyTheTopOfPlainWater_IsClear()
        => Assert.Contains("bool clear = _Sc_LookWater.w > 0.5 && top && !painted && i.water.x > 0.5;", Water);

    /// <summary>With the switch off, every step takes the rule the shallows had before.</summary>
    [Theory]
    [InlineData("0.60 + vertical + 0.45 * max(column - vertical, 0.0)")]
    [InlineData("BbtsWaterBed(bed, waterHue, vertical)")]
    [InlineData("BbtsWaterClear(waterHue, way)")]
    [InlineData("ownBody * (1.0 + 1.3 * exp(-0.55 * vertical) * nearWater)")]
    [InlineData("if (!clear && lab > 0.0 && shallow > 0.0 && webNear > 0.0")]
    public void ThePlainRule_IsStillThere(string rule) => Assert.Contains(rule, Water);

    /// <summary>The richer path reads the depth and the scene's copy, which Low and Potato do not have: it stays inside the block
    /// that asks for them, and those tiers' water stays behind it.</summary>
    [Fact]
    public void TheShallows_StayInsideTheBlockThatHasTheDepth()
    {
        string water = Water;
        int depthBlock = water.IndexOf("if (_Sc_ScreenFx > 0.5 && mode < 3.5)", StringComparison.Ordinal);
        int lowerTiers = water.IndexOf("else if (mode < 3.5 && !dive && !painted)", StringComparison.Ordinal);
        Assert.True(depthBlock > 0 && lowerTiers > depthBlock);
        foreach (string call in new[] { "BbtsShallowWay(", "BbtsShallowShore(", "BbtsShallowClear(", "BbtsShallowBed(", "BbtsShallowBody(", "BbtsWebOnBed(", "BbtsLapLine(" })
        {
            int at = water.IndexOf(call, StringComparison.Ordinal);
            Assert.InRange(at, depthBlock, lowerTiers);
            Assert.Equal(at, water.LastIndexOf(call, StringComparison.Ordinal));
        }
    }

    /// <summary>Threads thinner than a pixel flicker, on a lake seen from a hill as much as on the sea.</summary>
    [Fact]
    public void TheWebOfLight_EndsBeforeItsThreadsAreThinnerThanAPixel()
    {
        string shallows = Read("Shaders", "WaterShallows.hlsl");
        Assert.Contains("(1.0 - smoothstep(0.10, 0.35, pixel))", shallows);
        Assert.Contains("BbtsLightWebShare(deep, way, eyeDist, abs(Vw.y))", Water);
    }

    /// <summary>The depth buffer measures along the view axis: read as it is, the same spot of water changed its colour as the player
    /// turned the camera. The clear shallows take the eye's ray; the plain rule keeps its measure, or the switch would lie.</summary>
    [Fact]
    public void TheClearShallows_MeasureAlongTheEyesRay()
    {
        Assert.Contains("float ray = column * eyeDist / max(fragEye, 1e-3);", Water);
        Assert.Contains("float deep = ray * max(abs(Vw.y), 0.08);", Water);
        Assert.Contains("clear ? BbtsShallowShore(BbtsShallowWay(deep, ray), saturate(i.water.y)) : 0.60 + vertical", Water);
        Assert.Contains("float behind = clear ? ray : column;", Water);
    }

    /// <summary>The bed goes down in whole blocks, and pale sand met deep blue in one hard cut. The distance to the bank, which the
    /// mesher hands over smooth across the blocks, softens it. Nothing may move the deep far out (there the bound is 0) or what lies
    /// just under the surface, or the sea would change its colour and a sunken stone get a ring.</summary>
    [Fact]
    public void TheStepIntoTheDeep_IsSoftenedByTheDistanceToTheBank()
    {
        Assert.Contains("return way + 0.35 * clamp(lerp(4.5, 1.0, shore) - way, -4.0 * shore, 2.0 * min(way, 1.0));", Read("Shaders", "WaterShallows.hlsl"));
        Assert.Contains("new Vector4(1f + open * 0.25f, foam * 0.25f, ", Read("Scripts", "ChunkMesher.BuildContext.cs")); // y = the shore
    }

    /// <summary>The web needs the direct sun, which heavy weather takes; with the switch off its strength stays 1 as before.</summary>
    [Fact]
    public void TheWebOfLight_GoesWithHeavyWeather()
    {
        string sky = Read("Scripts", "Sky.Look.cs");
        Assert.Contains("float web = 1f - (0.9f * Mathf.Clamp01(weatherIntensity) * clearShallows);", sky);
        Assert.Contains("new Vector4(WaterLook.Surface, web, ", sky);
    }

    /// <summary>By night a pond is dark and calm: the moon writes at most a tenth of the sun's web on its bed, a cloud's shadow dims
    /// the sun's, and the water closes over the bed sooner. The switch for the shallows leaves the plain rule out of it.</summary>
    [Fact]
    public void ThePondAtNight_HasNoLitFloor()
    {
        Assert.Contains("webShare *= max(smoothstep(0.0, 0.20, ndl) * shadow * cloudSun, 0.1 * BbtsMoonUp());", Water);
        Assert.Contains("way += clear ? 0.9 * BbtsWaterNight() : 0.0;", Water);
    }

    /// <summary>Flat ground is whole up to a block's border, or the dense web is cut into a grid of one metre; the plain rule keeps
    /// the turn it had. The sharpened bed ends where the blur begins, or the step between them follows the player as a ring.</summary>
    [Fact]
    public void TheClearBed_HasNeitherAGridNorARing()
    {
        Assert.Contains("webShare *= BbtsFlatBed(bedWp, eyeDist, float2(-1.25, -0.25));", Water);
        Assert.Contains("float ground = BbtsFlatBed(bedWp, eyeDist, float2(-1.0, 1.0));", Water);
        Assert.Contains("* (1.0 - smoothstep(1.5, 4.0, way));", Water);
        Assert.Contains("lerp(clear ? 0.0 : 0.5, 3.0, bedBlur)", Water);
    }
}
