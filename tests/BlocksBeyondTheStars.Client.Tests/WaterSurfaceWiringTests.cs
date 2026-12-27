// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// Source guards for the open surface of the water (LOOK.md §11): a shader and a component that needs Unity cannot load here.
/// What they hold is who gets the new surface, that the one before it is still there behind the switch, and that the near
/// water and the far sea take the same one.
/// </summary>
public sealed class WaterSurfaceWiringTests
{
    private static string Read(string folder, string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", folder, file)).Replace("\r\n", "\n");

    private static string Water => Read("Shaders", "BlockAtlasTransparent.shader");

    private static string Surface => Read("Shaders", "WaterSurface.hlsl");

    /// <summary>One number in the water's look, 2 or 1, so the near water and the far sea can never show different surfaces.</summary>
    [Fact]
    public void TheSwitch_TravelsWithTheWatersLook()
    {
        Assert.Contains("HighDetails.DesktopClass && !SurfaceOff ? 2f : 1f;", Read("Scripts", "WaterLook.cs"));
        Assert.Contains("new Vector4(WaterLook.Surface, web, ", Read("Scripts", "Sky.Look.cs"));
        Assert.Contains("case \"water\": WaterLook.SurfaceOff = true; return true;", Read("Scripts", "LookProbe.cs"));
    }

    /// <summary>A browser builds its shaders as the game starts: what it never draws must not even be compiled there.</summary>
    [Fact]
    public void TheBrowser_DoesNotCompileTheOpenSurface()
    {
        Assert.Contains("#if !defined(SHADER_API_GLES3) && !defined(SHADER_API_WEBGPU)\n#define BBTS_SEA_SURFACE 1", Surface);
        string water = Water;
        foreach (string line in water.Split('\n').Where(l => l.Contains("BbtsSea", StringComparison.Ordinal)))
        {
            int at = water.IndexOf(line, StringComparison.Ordinal);
            int opened = water.LastIndexOf("#ifdef BBTS_SEA_SURFACE", at, StringComparison.Ordinal);
            Assert.True(opened > water.LastIndexOf("#endif", at, StringComparison.Ordinal), $"outside the guard: {line.Trim()}");
        }
    }

    /// <summary>The sides of a body of water, a painted tile, the view from below and whatever carries no water mode keep theirs.</summary>
    [Fact]
    public void OnlyTheTopOfPlainWater_TakesIt()
        => Assert.Contains("bool sea = _Sc_LookWater.x > 1.5 && mode > 0.5 && abs(N.y) > 0.5 && !dive && !painted;", Water);

    /// <summary>With the switch off every step takes the function it had before.</summary>
    [Theory]
    [InlineData("{ wave = BbtsWaterSlope(i.wp.xz, t, eyeDist, abs(Vw.y)); }")]
    [InlineData("float2 bedUV = screenUV + wave.xy * (0.60 * (1.0 - depth01) / max(eyeDist * 0.35, 1.0));")]
    [InlineData("BbtsWaterMirror(facing, shallow * lab, flatDist, saturate(i.sky * 2.0))")]
    [InlineData("skyCol = BbtsMirrorClouds(skyCol, _Sc_Sky.rgb, normalize(lerp(Rw, skyRay, 0.35)));")]
    [InlineData("BbtsSunPath(")]
    [InlineData("int steps = 14;")]
    public void TheSurfaceBefore_IsStillThere(string rule) => Assert.Contains(rule, Water);

    /// <summary>The band of froth along a shore is a thin veil three blocks wide: white in a warm sun's colour, it lay on dark water as
    /// brown mud. The open surface has its line at the bank instead; the plain rule keeps the band.</summary>
    [Fact]
    public void AVeilOfFroth_IsNotDrawn()
    {
        Assert.Contains("foam = sea ? 0.0 : foam;", Water);
        Assert.Contains("float foam = i.water.y * open;", Water);
        Assert.Contains("BbtsSeaBankLine(i.wp, Vw, t, screenUV, eyeDist)", Water);
    }

    /// <summary>From below the surface mirrored the sky at one strength everywhere, and a ray for each ripple either met something on
    /// the screen or not: red and blue specks at sunset (#4718). Nothing is mirrored there now but the water's own murk.</summary>
    [Fact]
    public void FromBelow_NothingIsMirroredButTheWater()
    {
        string water = Water;
        Assert.Contains("float mirror = dive ? 0.0\n", water);
        int none = water.IndexOf("steps = dive ? 0 : steps;", StringComparison.Ordinal);
        Assert.InRange(none, 1, water.IndexOf("[loop] for (int k = 0; k < steps; k++)", StringComparison.Ordinal));

        int from = water.IndexOf("if (dive)\n", StringComparison.Ordinal);
        string below = water[from..water.IndexOf("else\n", from, StringComparison.Ordinal)];
        Assert.Contains("top ? BbtsWaterBelow(Vw, lull)", below);
        Assert.Contains("_Sc_FogSky.rgb", below); // the murk: _Sc_Sky keeps the colour of the sky under water
        Assert.DoesNotContain("_Sc_Sky", below);
        Assert.DoesNotContain("BbtsMirrorSky", below);
        Assert.Contains("BbtsSkyLightScale(i.sky)", below); // the murk knows no cave: a pool in one would glow
        Assert.Contains("painted ? lerp(own, col, alpha) : own", below); // a player's own water picture stays
        Assert.Contains("if (Vw.y <= 0.0) { return float2(1.0, 1.0); }", Read("Shaders", "LookSurface.hlsl")); // no lid on the lake while the eye comes up through it
    }

    /// <summary>The surface reads the depth and the scene's copy, which Low and Potato do not have.</summary>
    [Fact]
    public void TheOpenSurface_StaysInsideTheBlockThatHasTheDepth()
    {
        string water = Water;
        int depthBlock = water.IndexOf("if (_Sc_ScreenFx > 0.5 && mode < 3.5)", StringComparison.Ordinal);
        int lowerTiers = water.IndexOf("else if (mode < 3.5 && !dive && !painted)", StringComparison.Ordinal);
        Assert.True(depthBlock > 0 && lowerTiers > depthBlock);
        Assert.InRange(water.IndexOf("BbtsSea", StringComparison.Ordinal), depthBlock, lowerTiers);
        Assert.InRange(water.LastIndexOf("BbtsSea", StringComparison.Ordinal), depthBlock, lowerTiers);
    }

    /// <summary>Everything in an octave of ripples hangs on its number, never on its place in the sum: otherwise the ripples change
    /// where the next octave takes over, and a ring lies on the sea. That goes for the last digit of its length as well: in world
    /// coordinates of some thousand metres a length that is off by a twenty-thousandth shifts the wave by a third of its
    /// length.</summary>
    [Fact]
    public void TheRipples_ChangeOctavesWithoutARing()
    {
        string surface = Surface;
        Assert.Contains("float octave = o + 4.0 - k;\n        float size = BbtsSeaSize(octave);", surface);
        Assert.Contains("BbtsRipple(q, size, octave, t) * (k == 0 ? f : k == 4 ? 1.0 - f : 1.0);", surface); // the longest comes and the finest goes in step
        Assert.Contains("q -= one * size;", surface);
        Assert.Equal(2, surface.Split("exp2(1.07").Length); // one place works a length out
    }

    /// <summary>Sums of sine trains crossed into a woven pattern on a calm lake, and one sine alone drew even stripes over the water
    /// of the lower tiers.</summary>
    [Fact]
    public void TheWaves_AreNoSumOfRegularTrains()
    {
        string slope = Surface[Surface.IndexOf("float3 BbtsSeaSlope(", StringComparison.Ordinal)..Surface.IndexOf("float3 BbtsSeaHue(", StringComparison.Ordinal)];
        Assert.DoesNotContain("sin(", slope);
        Assert.DoesNotContain("sincos(", slope);
        string drawn = Water[..Water.IndexOf("Built-in RP (original, unchanged)", StringComparison.Ordinal)]; // the game never draws the part behind it
        Assert.Contains("* BbtsPlainGlint(i.wp.xz, t, eyeDist, abs(Vw.y));", drawn);
        Assert.DoesNotContain("sin(i.wp.x * 1.7 + i.wp.z * 1.3", drawn);
    }

    /// <summary>A mirrored cloud's side stood on the lake as a straight upright cut. The near water and the far sea look the clouds up
    /// by the same broken ray and the same smear, or the image jumps where the chunks end.</summary>
    [Fact]
    public void TheMirroredClouds_BreakAlikeNearAndFar()
    {
        const string lookup = "BbtsSeaCloudRay(Rw, skyRay, BbtsSeaPush(wave.xy, Vw)), BbtsSeaSoft(wave.z))";
        Assert.Contains(lookup, Water);
        Assert.Contains(lookup, Surface);
        Assert.Contains("BbtsSeaBright(", Water);
        Assert.Contains("BbtsSeaBright(BbtsSeaMirror(facing, 0.0, dist, 1.0), seen.a, facing)", Surface);
        Assert.Contains("BbtsSeaBright(mirror, seen.a, facing), saturate(i.sky * 2.0)) * (1.0 - haze);", Water); // the veil comes off last, as out there
    }

    /// <summary>A ripple turns the mirrored ray against its slope. A push the other way cancels that some 20 degrees down, and the
    /// image of a cloud or a bank stands there as stiff as a post. It is still whole 38 degrees down: the lake before the viewer's
    /// feet holds the steep flank of a cloud whose crown the picture cuts off, and that stood there as an upright edge.</summary>
    [Fact]
    public void ThePush_GoesTheWayTheRippleTurnsTheRay()
    {
        Assert.Contains("return float3(slope.x, 0.0, slope.y) * -saturate(1.5 + 0.8 * Vw.y);", Surface);
        Assert.Contains("normalize(Rw + BbtsSeaPush(wave.xy, Vw) * 0.5)", Water);
    }

    /// <summary>Only a cloud in the sun is mirrored beyond its due: in rain and by night a grey lid lay on the lake. A cloud hidden
    /// behind a bank adds nothing, or its outline shows in the bank's image.</summary>
    [Fact]
    public void TheStrongerMirror_IsForASunlitCloudInSight()
    {
        Assert.Contains("return float4(sky, bright * saturate(_Sc_LookWater.y) * (1.0 - BbtsWaterNight()));", Surface);
        Assert.Contains("return float4(lerp(sky, sum, cover), cover);", Surface);
        Assert.Contains("mirror = lerp(mirror, bareMirror, shore.a);", Water);
    }

    /// <summary>With all of its shade at one even tone, and that shade mirrored beyond its due, a cloud lay on the lake as a grey slab.
    /// By day the light rises evenly to the crown and the shade lets the sky through; rain and night keep the cloud as it was.</summary>
    [Fact]
    public void AMirroredCloud_IsItsLitCrownAndNoGreySlab()
    {
        string surface = Surface;
        Assert.Contains("float sunny = fair * (1.0 - BbtsWaterNight());", surface);
        Assert.Contains("lit = lerp(lit, max(0.45 * lit, crown), sunny);", surface);
        Assert.Contains("* foot * (1.0 - 0.75 * sunny * (1.0 - smoothstep(0.0, 0.6, lit)));", surface);
        Assert.Contains("bright = lerp(bright, lit, cover);", surface); // only what is lit is mirrored beyond its due
        Assert.Contains("float foot = smoothstep(0.0, 0.12, d.y);", surface); // it ends in the horizon, as the drawn one's does
    }

    /// <summary>The see-through curtains of the aurora are in no copy of the scene: the water knows them by three globals, as many
    /// curtains as the mirror hands over.</summary>
    [Fact]
    public void TheAurora_IsHandedToTheMirror()
    {
        string mirror = Read("Scripts", "AuroraMirror.cs");
        Assert.Contains("private const int Curtains = 3; // BBTS_MIRROR_AURORAS", mirror);
        Assert.Contains("#define BBTS_MIRROR_AURORAS 3\n", Surface);
        foreach (string id in new[] { "_Sc_AuroraAt", "_Sc_AuroraSide", "_Sc_AuroraUp" })
        {
            Assert.Contains($"Shader.PropertyToID(\"{id}\")", mirror);
            Assert.Contains($"float4 {id}[BBTS_MIRROR_AURORAS];", Surface);
        }

        Assert.Contains("BbtsMirrorGlow(d, horizon) + BbtsMirrorAurora(d);", Surface);
    }

    /// <summary>The sun turns a little every frame. A grid of sparkles that turned with it about the world's origin would slide under
    /// the water by metres a second, and every point would flash for a single frame.</summary>
    [Fact]
    public void TheSparkles_StandStillWhileTheSunTurns()
    {
        string surface = Surface;
        Assert.Contains("sincos(round(atan2(sunWay.y, sunWay.x) * 5.0929582) * 0.1963495, gridWay.y, gridWay.x);", surface);
        Assert.Contains("float2 at = float2(dot(p, float2(-gridWay.y, gridWay.x)), dot(p, gridWay));", surface);
        Assert.DoesNotContain("dot(p, sunWay)", surface);
    }

    /// <summary>Under a closed deck no sun flashes on the ripples; without the open surface the glitter keeps its number.</summary>
    [Fact]
    public void TheGlitter_GoesWithHeavyWeather()
    {
        Assert.Contains("=> Surface > 1.5f ? 1f - (0.9f * Mathf.Clamp01(weatherIntensity)) : 1f;", Read("Scripts", "WaterLook.cs"));
        Assert.Contains("WaterLook.GlitterLeft(weatherIntensity) * Mathf.Clamp(GameLook.WaterGlitterNow, 0f, 3f)", Read("Scripts", "Sky.Look.cs"));
    }

    /// <summary>The mirror lays the drawn clouds' own outlines into the water: every cloud hands over its silhouette, and the
    /// array has as many slices as there are silhouettes.</summary>
    [Fact]
    public void TheClouds_AreMirroredInTheirOwnOutlines()
    {
        Assert.Contains("CloudShapes.Build(pixels, Heaps, tall);", Read("Scripts", "Clouds.Heap.cs"));
        Assert.Contains("_mirror.Shape(i, texIndex, ", Read("Scripts", "Clouds.cs"));
        Assert.Contains("Shader.PropertyToID(\"_Sc_CloudShapes\")", Read("Scripts", "CloudShapes.cs"));
        Assert.Contains("TEXTURE2D_ARRAY(_Sc_CloudShapes);", Surface);
    }

    /// <summary>At night the moon lights the deck and in bad weather the whole sky does, not the sun: the mirrored clouds take the
    /// direction the drawn ones are lit from.</summary>
    [Fact]
    public void TheMirroredClouds_AreLitFromWhereTheDrawnOnesAre()
    {
        string clouds = Read("Scripts", "Clouds.cs");
        Assert.Contains("_mirror.Publish(_paint.Lit.linear, _paint.Shade.linear, sunDir);", clouds);
        Assert.Contains("Shader.PropertyToID(\"_Sc_CloudFrom\")", clouds);
        Assert.Contains("Shader.SetGlobalVector(FromId, from);", clouds);
        Assert.Contains("float3 from = normalize(_Sc_CloudFrom.xyz + float3(0.0, 1e-4, 0.0));", Surface);
        Assert.DoesNotContain("BbtsSkySunDir()", Surface);
    }

    /// <summary>The chunks end in the middle of the sea: if the far one kept another surface, a ring would stand there.</summary>
    [Fact]
    public void TheFarSea_TakesTheSameSurface()
    {
        string far = Read("Shaders", "FarTerrain.shader");
        Assert.Contains("#include \"WaterSurface.hlsl\"", far);
        Assert.Contains("bool openSea = mirrors && _Sc_LookWater.x > 1.5;", far);
        Assert.Contains("wave = BbtsSeaSlope(i.wp.xz, _Time.y, eyeDist, abs(Vw.y));", far);
        Assert.Contains("BbtsSeaFar(col, _Sc_Sky.rgb, Vw, wave, waterHue, ", far);
    }
}
