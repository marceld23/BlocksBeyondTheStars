// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// Source guards for the finer air (LOOK.md §1, §10, §20): clean days, the moon's side at night, the thin glow of airless
/// worlds, the range layers and the clouds' light. The classes need Unity and the shaders a graphics card, so neither runs
/// here; what is held is who gets it, that every part can be switched off, and that off is the plain picture.
/// </summary>
public sealed class AirLookWiringTests
{
    private static string Read(string folder, string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", folder, file));

    private static string Air => Read("Scripts", "AirLook.cs");

    private static string Common => Read("Shaders", "AtmosphereCommon.hlsl");

    /// <summary>Low, Potato, phones and the browser pay nothing: each value is 0 there, but for the high sun's share in the sky's own
    /// colour, which every preset takes. Each has its own switch, so one build can show the old and the new picture side by side.</summary>
    [Theory]
    [InlineData("Clean = GameLook.FineLight ? day * (1f - Ramp(0.10f, 0.70f, weather)) * (1f - Mathf.Clamp01(haze)) : 0f;")]
    [InlineData("float day = air && !AirOff ?")]
    [InlineData("float night = planet && !NightRimOff && GameLook.FineLight ?")]
    [InlineData("CloudLight => GameLook.FineLight && !CloudLightOff ? 1f : 0f;")]
    [InlineData("if (ThinGlowOff || !GameLook.FineLight)")]
    [InlineData("RangeLayersOff || !GameLook.FineLight ? Vector4.zero :")]
    public void EveryPart_HasItsTierAndItsSwitch(string gate)
        => Assert.Contains(gate, Air);

    /// <summary>A switch whose token <c>-lookOff</c> does not know changes nothing, and nobody would notice.</summary>
    [Theory]
    [InlineData("case \"cleanair\": AirLook.AirOff = true;")]
    [InlineData("case \"rangelayers\": AirLook.RangeLayersOff = true;")]
    [InlineData("case \"cloudlight\": AirLook.CloudLightOff = true;")]
    [InlineData("case \"thinglow\": AirLook.ThinGlowOff = true;")]
    [InlineData("case \"nightrim\": AirLook.NightRimOff = true;")]
    public void EverySwitch_HasItsToken(string token)
        => Assert.Contains(token, Read("Scripts", "LookProbe.cs"));

    [Fact]
    public void TheCostlyParts_AreForHighOnly()
    {
        Assert.Contains("FxKit.Preset == QualityPreset.High ? CloudLight : 0f", Air); // the small heads: nine hashes a pixel
        Assert.Contains("FxKit.Preset == QualityPreset.High ? 4f : 3f", Air);         // the rows of the ranges
        Assert.Contains("if (fine > 0.0 && _Sc_CloudLook.y > 0.0)", Read("Shaders", "Cloud.shader"));
    }

    /// <summary>The evenings were liked as they are: clean air begins above the height of an evening sun, and a sky painted in the
    /// data keeps its colour at every hour.</summary>
    [Fact]
    public void AnEvening_AndAPaintedSky_StayAsTheyWere()
    {
        Assert.Contains("EveningEnds = 0.32f, DayBegins = 0.60f;", Air);
        Assert.Contains("SkyClean = painted ? 0f : Clean *", Air);
        Assert.Contains("AirLook.SunWarmth(Golden,", Read("Scripts", "Sky.StarLight.cs"));
        Assert.Contains("HighDay(float seenDay) => Ramp(0.58f, 0.85f, seenDay);", Read("Scripts", "Sky.Look.cs"));
        Assert.Contains("CoolSide() => (Mathf.Lerp(55f, 36f, HighSun),", Air);
        Assert.Contains("Color ownNight = PaintedSky(Game) ? nightSky :", Read("Scripts", "Sky.cs"));
        Assert.Contains("float amount = PaintedSky(Game) ? 0f :", Read("Scripts", "Sky.Look.cs"));
    }

    /// <summary>A WebGL 2 tab translates the code behind a uniform even when that uniform is always 0, and its first start is slow
    /// enough (#4622); Low and Potato pay for it with registers in every pixel. There these values are constants, so the compiler
    /// drops what stands behind them.</summary>
    [Theory]
    [InlineData("AtmosphereCommon.hlsl", "_Sc_AirLook")]
    [InlineData("AtmosphereCommon.hlsl", "_Sc_NightLook")]
    [InlineData("AtmosphereCommon.hlsl", "_Sc_NightAir")]
    [InlineData("AtmosphereCommon.hlsl", "_Sc_ThinGlow")]
    [InlineData("Cloud.shader", "_Sc_CloudLook")]
    [InlineData("FarAir.hlsl", "_Sc_RangeStyle")]
    public void TheBrowser_LowAndPotato_GetTheSwitchesAsConstants(string file, string name)
        => Assert.Contains($"BBTS_FINE_SWITCH(float4, {name});", Read("Shaders", file));

    /// <summary>With the globals at 0 the haze works with the numbers it had: the first value of every pair.</summary>
    [Theory]
    [InlineData("_Sc_LookDay.z * lerp(0.4, 0.75, clean)")]
    [InlineData("path *= lerp(1.0, 0.40 + 0.60 * smoothstep(0.0, 0.65, path), clean);")]
    [InlineData("smoothstep(_Sc_LookDay.z * lerp(0.2, 0.75, clean), _Sc_LookDay.z * lerp(1.0, 2.4, clean), camDist)")]
    [InlineData("lerp(float4(0.62, 0.18, 0.60, 0.90), float4(0.70, 0.42, 0.72, 0.97), clean)")]
    [InlineData("smoothstep(0.0, _Sc_AirLook.z > 0.0 ? _Sc_AirLook.z : 0.40, saturate(up))")]
    [InlineData("if (_Sc_NightAir.a > 0.0)")]
    [InlineData("form += _Sc_NightLook.x * 2.20 * saturate(dot(N, -_Sc_LookSunDir.xyz));")]
    [InlineData("return albedo + float3(0.030, 0.036, 0.050) * (black * _Sc_NightLook.z);")]
    public void WithoutIt_TheHazeAndTheNight_AreThePlainOnes(string rule)
        => Assert.Contains(rule, Common);

    /// <summary>Clean air is a world's; the menu, the flight view and a world without air must not keep the last one's. On such a
    /// world the far ground falls off into the glow, so the last world's mist must be gone too.</summary>
    [Fact]
    public void ALeftWorld_LeavesNoAirBehind()
    {
        Assert.Contains("AirLook.Off();", Read("Scripts", "Sky.cs"));
        Assert.Contains("AirLook.Off();", Read("Scripts", "Sky.Look.cs"));
        string mist = Read("Scripts", "Sky.Mist.cs");
        Assert.Contains("AirLook.AirGone();", mist);
        Assert.Contains("SetFog(ThinAir(seenDay));", mist);
        Assert.Contains("AirLook.PublishThinGlow(Color.clear);", mist); // … and a world with air must not end in the last moon's glow
        Assert.Contains("Shader.SetGlobalVector(FogHeightId, new Vector4(0f, 1f, 0f, 0f));", mist); // nor the hot mist of a lava lake
    }

    /// <summary>The thin glow and the moon's side belong to a body one stands on. The inside of a ship out in space is a world with a
    /// black sky and a day of its own as well: a glow outside its windows would be a horizon in open space.</summary>
    [Fact]
    public void WithoutGroundUnderfoot_ThereIsNoGlowAndNoMoonSide()
    {
        string ground = Air[Air.IndexOf("bool OnGround(GameBootstrap game)", StringComparison.Ordinal)..];
        ground = ground[..ground.IndexOf(';', StringComparison.Ordinal)];
        foreach (string place in new[] { "!game.SpaceViewActive", "!game.OnFootInSpace", "string.IsNullOrEmpty(game.StationName)", "game.LoadingPlanetType != \"ship_interior\"" })
        {
            Assert.Contains(place, ground);
        }

        Assert.Contains("\"key\": \"ship_interior\"", File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "data", "planets.json")));
        Assert.Contains("FogEnabled && AirLook.AirlessGround(Game) ?", Read("Scripts", "Sky.Mist.cs"));
        Assert.Contains("!AirLook.AirlessGround(Game) ||", Read("Scripts", "FarRanges.cs"));
        Assert.Contains("AirLook.PublishNight(ShaderColor.Srgb(sky), sunY, seenDay, AirLook.OnGround(Game),", Read("Scripts", "Sky.cs"));
    }

    /// <summary>A world without air may have a day sky of its own (the crystal world). Above its atmosphere line that sky turns black,
    /// and the pale ground stood like a wall before it: there the glow belongs as well, but not over a world with air, whose ground
    /// has clouds and ranges, and not in a station, a ship or the flight view.</summary>
    [Fact]
    public void AHighHill_OfAWorldWithoutAir_HasTheGlowToo()
    {
        string hill = Air[Air.IndexOf("bool hill =", StringComparison.Ordinal)..];
        hill = hill[..hill.IndexOf(';', StringComparison.Ordinal)];
        foreach (string rule in new[] { "game.OnFootAbovePlanet", "env.AtmosphereDensity <= 0.05f", "!game.SpaceViewActive", "!game.InEva", "game.LoadingPlanetType != \"ship_interior\"" })
        {
            Assert.Contains(rule, hill);
        }

        Assert.Contains("return hill || (env.SpaceSky && OnGround(game));", Air);
    }

    /// <summary>The glow is the colour the far ground ends in and nothing else: what mirrors the sky (hulls, crystals, ice) reads
    /// _Sc_FogSky and keeps the black one, and no sunbeam may show in it.</summary>
    [Fact]
    public void TheThinGlow_IsNoSkyAndNoAir()
    {
        Assert.Contains("sky = _Sc_ThinGlow.a > 0.0 ? _Sc_ThinGlow.rgb : sky;", Common);
        Assert.Contains("return _Sc_Fog.w > 0.5 && _Sc_ThinGlow.a <= 0.0;", Common);
        Assert.DoesNotContain("SetGlobalVector(FogSkyId, glow)", Read("Scripts", "Sky.Mist.cs"));
    }

    /// <summary>In a ship's cabin in the evening the haze's strength lies a little below 0. The night air divides by its own amount,
    /// so it must hand such a haze back untouched.</summary>
    [Fact]
    public void TheNightAir_StaysOutOfACabin()
    {
        string air = Common[Common.IndexOf("float4 BbtsNightAir(", StringComparison.Ordinal)..];
        air = air[..air.IndexOf("max(all, 1e-4)", StringComparison.Ordinal)];
        Assert.Contains("* saturate(_Sc_Fog.z);", air);
        Assert.Contains("if (thin <= 0.0)", air);
    }

    /// <summary>Under the crown of a giant tree no skylight is left. While the night air went by that alone, the trunk stood as a black
    /// hole in the land; the metres between it and the eye lie outdoors. With the eye in a cave there is still none.</summary>
    [Fact]
    public void TheNightAir_LiesBeforeThingsWithoutSkylightToo()
    {
        Assert.Contains("float open = max(saturate(skylight * 2.0), 0.7 * smoothstep(15.0, 45.0, camDist));", Common);
        Assert.Contains("* open * saturate(_Sc_FogHeight.w)", Common);
    }

    /// <summary>The far land asks which look the ranges have, so it is told every frame: told only while ranges stood there, Low kept
    /// the look of High after a change of the preset, and the far land of a new world jumped to its look after a second.</summary>
    [Fact]
    public void TheFarLand_KnowsItsLook_WithoutRangesToo()
    {
        string ranges = Read("Scripts", "FarRanges.cs");
        int told = ranges.IndexOf("Shader.SetGlobalVector(StyleId, AirLook.RangeStyle());", StringComparison.Ordinal);
        Assert.InRange(told, ranges.IndexOf("private void LateUpdate()", StringComparison.Ordinal), ranges.IndexOf("bool open = source != null", StringComparison.Ordinal));
        Assert.Contains("Shader.SetGlobalVector(StyleId, Vector4.zero);", ranges);
        Assert.Contains("if (_Sc_RangeLook.x > 0.0 && _Sc_RangeStyle.x > 0.5)", Read("Shaders", "FarTerrain.shader")); // a landmark's foot lies in the same mist
    }

    /// <summary>The rows are cut off early above the highest summit they can have. Set below it, that cut stood in the picture as a flat
    /// top.</summary>
    [Fact]
    public void NoSummit_IsCutFlat()
    {
        Assert.Contains("clip(min(0.118 * land +", Rows);
        Assert.Contains("float tall = land * lerp(0.046, 0.094, back);", Rows);
        Assert.Contains("tall * (0.20 + 0.84 * crest.x)", Rows);
        Assert.Contains("h * 1.25, _Sc_RangeLook.w)", Read("Shaders", "Atmosphere.shader")); // the highest crest
        Assert.True(0.094 * (0.20 + (0.84 * 1.25)) <= 0.118);
    }

    /// <summary>The ring hides clouds, sun and moons behind it, so a pixel of it is mountain or sky: blended edges stood as a bright
    /// outline before every cloud, and a ring that fades let the clouds through the mountains. No row is paler than what stands
    /// behind it.</summary>
    [Fact]
    public void TheRanges_AreSolid_AndNeverPalerThanWhatStandsBehindThem()
    {
        Assert.Contains("clip(min(0.5 - open,", Rows);
        Assert.Contains("tone = min(tone, lerp(1.0, 0.97 * behind", Rows);
        Assert.Contains("(1.0 - behind), rise * (2.0 - rise)));", Rows); // only up at the crest: a dark foot is a hard edge on the pale land in front
        Assert.Contains("* BbtsCloudBehind(Vw,", Read("Shaders", "FarTerrain.shader")); // nor is a mountain of the land itself
    }

    /// <summary>HLSL works out both sides of <c>a ? b : c</c>, and their <c>clip</c> too. While the two looks of the ranges stood in one,
    /// each cut its shape out of the other: islands hung in the air with the rows on, and no range was left with them off.</summary>
    [Fact]
    public void TheTwoLooksOfTheRanges_NeverCutEachOther()
    {
        string sky = Read("Shaders", "Atmosphere.shader");
        Assert.Contains("[branch] if (_Sc_RangeStyle.x > 0.5) { return RangeRows(d, i.positionCS.xy); }", sky);
        Assert.Contains("return FarRanges(d, i.positionCS.xy);", sky);
        Assert.DoesNotContain(": FarRanges(", sky);
    }

    /// <summary>A row stands on the land before it and is solid down to the ring's lower end, and the last land ends in the mist the first
    /// row stands in: the same function, or a bright strip lies between the two. From above the land's edge lies below the level
    /// line; a rule that never went below it left the rows hanging over that strip.</summary>
    [Fact]
    public void ARow_StandsOnTheLandBeforeIt()
    {
        Assert.Contains("edge * (edge > 0.0 ? 1.0 : lerp(0.92, 0.45, back))", Rows);
        Assert.Contains("BBTS_RANGE_MIST", Rows);
        Assert.Contains("BbtsRangeMist(hz.rgb, i.air.y)", Read("Shaders", "FarTerrain.shader"));
        string ranges = Read("Scripts", "FarRanges.cs");
        Assert.Contains("(sea ? source.SeaLevel : ground + 1f) - _askedEye", ranges);
        Assert.Contains("(_edgeNow[i] - eye) / _askedRange, LowestEdge, 0.09f)", ranges);
        Assert.Contains("Shader.SetGlobalVector(LookId, Vector4.zero);", ranges); // no ranges, no mist at the end of the land
    }

    /// <summary>The browser builds its shaders as the game starts, so it does not even compile what only Medium and High draw.</summary>
    [Fact]
    public void TheBrowser_DoesNotCompileTheRows()
    {
        string far = Read("Shaders", "FarAir.hlsl");
        Assert.Contains("#if !defined(SHADER_API_GLES3) && !defined(SHADER_API_WEBGPU)\n#define BBTS_RANGE_ROWS 1", far.Replace("\r\n", "\n", StringComparison.Ordinal));
        Assert.Contains("#ifdef BBTS_RANGE_ROWS", Read("Shaders", "FarTerrain.shader"));
        Assert.Contains("#ifdef BBTS_RANGE_ROWS", Read("Shaders", "Atmosphere.shader"));
    }

    private static string Rows
    {
        get
        {
            string sky = Read("Shaders", "Atmosphere.shader");
            string rows = sky[sky.IndexOf("half4 RangeRows(", StringComparison.Ordinal)..];
            return rows[..rows.IndexOf("#endif", StringComparison.Ordinal)];
        }
    }
}
