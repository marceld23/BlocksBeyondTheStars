// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The material of the blocks close to the player: which relief a block's faces wear, and that a tier without it, the
/// measurement switch and a tile a player painted keep the plain faces.
/// </summary>
public sealed class NearSurfaceTests
{
    private static readonly string[] NaturalCategories = { "terrain", "ore", "building" };

    private static readonly float[] PaintedVariants = { 0.98f, 1.02f }; // BlockTextureAtlas.CalmVariantTone

    private static GameContent LoadContent() => TestContent.Shared;

    private static string Read(string folder, string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", folder, file));

    [Theory]
    [InlineData("sand", NearSurface.Sand)]
    [InlineData("red_sand", NearSurface.Sand)]
    [InlineData("black_sand", NearSurface.Sand)]
    [InlineData("ash", NearSurface.Sand)]
    [InlineData("snow", NearSurface.Snow)]
    [InlineData("dirt", NearSurface.Soil)]
    [InlineData("mud", NearSurface.Soil)]
    [InlineData("tainted_soil", NearSurface.Soil)]
    [InlineData("grass", NearSurface.Turf)]
    [InlineData("mycelium", NearSurface.Turf)]
    [InlineData("stone", NearSurface.Rock)]
    [InlineData("basalt", NearSurface.Rock)]
    [InlineData("sandstone", NearSurface.Rock)]
    [InlineData("bedrock", NearSurface.Rock)]
    [InlineData("iron_ore", NearSurface.Ore)]
    [InlineData("wood_log", NearSurface.Bark)]
    [InlineData("giant_log", NearSurface.Bark)]
    [InlineData("tainted_log", NearSurface.Bark)]
    [InlineData("wood_log_b", NearSurface.SmoothBark)]
    [InlineData("wood_planks", NearSurface.Plank)]
    public void NaturalBlocks_WearTheReliefOfTheirMaterial(string key, NearSurface expected)
        => Assert.Equal(expected, NearSurfaceRules.Of(LoadContent().Blocks[key]));

    [Theory]
    [InlineData("water")]
    [InlineData("lava")]
    [InlineData("ice")]
    [InlineData("oil")]
    [InlineData("crystal")]
    [InlineData("gas")]
    [InlineData("alien_slime")]
    [InlineData("scrap_metal")]
    [InlineData("paul_petals")]
    [InlineData("iron_wall")]
    [InlineData("glass")]
    [InlineData("light_white")]
    public void BuiltWetAndLivingBlocks_StayPlain(string key)
        => Assert.Equal(NearSurface.None, NearSurfaceRules.Of(LoadContent().Blocks[key]));

    [Theory]
    [InlineData("server_rack")]
    [InlineData("fan")]
    [InlineData("blast_cube")]
    [InlineData("broken_machine")]
    [InlineData("geyser_vent")]
    public void ATileWithAPicture_ShowsNeitherReliefNorWornMetal(string key)
    {
        Assert.Equal(NearSurface.Picture, NearSurfaceRules.Of(LoadContent().Blocks[key]));
        Assert.Contains("return kind > BBTS_NEAR_TURF ? 0.0 : kind;", Read("Shaders", "NearSurface.hlsl"));
        Assert.Contains("worn = worn && held > 0.5 && card.g < 0.002;", Read("Shaders", "BlockAtlas.shader"));
    }

    [Fact]
    public void TheOresWithASheen_GetTheirReliefToo()
    {
        // The mesher gives iron, copper and titanium ore a trace of glow (ChunkMesher.BlockEmissionSlow), so to the shader they are no
        // natural faces; it has to ask the tile card for them all the same.
        string shader = Read("Shaders", "BlockAtlas.shader");
        Assert.Contains("bool oreSheen = _Sc_LookNear.x > 0.0 && i.mat.g > 0.3 && i.mat.a > 0.01 && i.mat.a < 0.35", shader);
        Assert.Contains("|| worn || oreSheen)", shader);
    }

    [Fact]
    public void ANewBlock_GetsAFittingRelief_FromItsDefinition()
    {
        Assert.Equal(NearSurface.None, NearSurfaceRules.Of(null));
        Assert.Equal(NearSurface.Sand, NearSurfaceRules.Of(new BlockDefinition { Key = "x", Category = "terrain", Granular = true }));
        Assert.Equal(NearSurface.Rock, NearSurfaceRules.Of(new BlockDefinition { Key = "x", Category = "terrain", RequiredTool = ToolKind.Drill }));
        Assert.Equal(NearSurface.Soil, NearSurfaceRules.Of(new BlockDefinition { Key = "x", Category = "terrain" }));
        Assert.Equal(NearSurface.None, NearSurfaceRules.Of(new BlockDefinition { Key = "x", Category = "terrain", Emission = 0.4f }));
        Assert.Equal(NearSurface.Picture, NearSurfaceRules.Of(new BlockDefinition { Key = "x", Category = "terrain", TileKind = "picture" }));
    }

    [Fact]
    public void NoBlock_ButNaturalOnes_WearsARelief()
    {
        foreach (var def in LoadContent().Blocks.Values.Where(b => NearSurfaceRules.Of(b) is not (NearSurface.None or NearSurface.Picture)))
        {
            Assert.Contains(def.Category, NaturalCategories);
            Assert.True(def.Solid && !def.Liquid, def.Key);
        }
    }

    [Fact]
    public void TheSidesOfTheGrassKinds_ShowTheirEarth()
    {
        Assert.Equal(NearSurface.Soil, NearSurfaceRules.OfFace("face_grass_side"));
        Assert.Equal(NearSurface.Soil, NearSurfaceRules.OfFace("face_alien_grass_side"));
        Assert.Equal(NearSurface.None, NearSurfaceRules.OfFace("face_crate_side"));
        Assert.Equal(NearSurface.None, NearSurfaceRules.OfFace("face_mushroom_cap_bottom"));
    }

    [Fact]
    public void TheVariantsTone_IsTakenBackToTheBlocksOwn()
    {
        Assert.Equal(NearSurfaceRules.SameTone, NearSurfaceRules.ToneCode(1f));
        foreach (float painted in PaintedVariants)
        {
            double seen = Math.Pow(painted, 2.2);
            double told = 1.0 + ((NearSurfaceRules.ToneCode(painted) - NearSurfaceRules.SameTone) / (double)NearSurfaceRules.ToneSteps);
            Assert.InRange(seen / told, 0.997, 1.003);
        }
    }

    [Fact]
    public void TheShader_CountsTheMaterialsAsTheRuleDoes()
    {
        string near = Read("Shaders", "NearSurface.hlsl");
        var defines = Regex.Matches(near, @"#define BBTS_NEAR_(?<name>[A-Z_]+) (?<code>[0-9.]+)", RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(5))
            .ToDictionary(m => m.Groups["name"].Value.Replace("_", string.Empty, StringComparison.Ordinal),
                m => float.Parse(m.Groups["code"].Value, CultureInfo.InvariantCulture));
        foreach (NearSurface surface in Enum.GetValues<NearSurface>().Where(s => s != NearSurface.None))
        {
            Assert.Equal((float)surface, defines[surface.ToString().ToUpperInvariant()]);
        }

        Assert.Contains($"- {NearSurfaceRules.SameTone}.0) / {NearSurfaceRules.ToneSteps}.0;", near);
    }

    [Fact]
    public void WithoutTheFinerLight_OrSwitchedOff_NothingOfItIsDrawn()
    {
        string look = Read("Scripts", "GameLook.Near.cs");
        Assert.Contains("NearVector => !FineLight || LookProbe.NearDetailOff\n            ? Vector4.zero", look);
        Assert.Contains("PublishNearSurface();", Read("Scripts", "GameLook.Light.cs"));

        // Every part asks its own share first; at 0 the block shader takes the plain way.
        string shader = Read("Shaders", "BlockAtlas.shader");
        Assert.Contains("bool worn = _Sc_LookNear.w > 0.0 && i.mat.g > 0.3", shader);
        Assert.Contains("float plain = _Sc_LookNear.y > 0.0 && kind > 0.5 ?", shader);
        Assert.Contains("if (_Sc_LookNear.z > 0.0 && natural * held > 0.0", shader);
        Assert.Contains("if (_Sc_LookNear.y > 0.0 && natural * held > 0.0)", shader);
        Assert.Contains("float2 reach = _Sc_LookNear.x > 0.0 && formed && kind > 0.5 ? BbtsNearShare(eyeDist) : float2(0.0, 0.0);", shader);
        Assert.Contains("if (nearPolish != 0.0)", shader);
        Assert.Contains("float keep = 1.0;", shader);
    }

    [Fact]
    public void TheGroundInTheSun_AndThePlainOfCrystal_AskTheirSwitchFirst()
    {
        string look = Read("Scripts", "GameLook.Near.cs");
        Assert.Contains("GroundVector => !FineLight || LookProbe.NearDetailOff ? Vector4.zero", look);
        Assert.Contains("Shader.SetGlobalVector(LookGroundId, GroundVector);", look);
        Assert.Contains("BBTS_FINE_SWITCH(float4, _Sc_LookGround);", Read("Shaders", "LookSurface.hlsl")); // the browser

        string shader = Read("Shaders", "BlockAtlas.shader");
        Assert.Contains("float gem = crystal ? _Sc_LookGround.y *", shader);
        Assert.Contains("if (_Sc_LookGround.x > 0.0 && natural * held > 0.0)", shader); // what a player painted keeps its brightness
        Assert.Contains("BbtsPaleKnee(albedo * (dot(tileMean, lumW)", shader); // the whole tile is weighed, so its pattern keeps its contrast
        Assert.Contains("lerp(0.82, 1.0, shadow), smoothstep(0.0, 0.25, L.y))", shader); // no jump of the crystal plain when the sun sets
    }

    [Fact]
    public void BlackRock_AndTheFlightView_GetNoBrightLineRoundTheirBlocks()
    {
        string shader = Read("Shaders", "BlockAtlas.shader");
        Assert.Contains("float lifted = 0.0;", shader);
        Assert.Contains("lifted = grown * smoothstep(0.04, 0.16, dot(albedo, lumW));", shader);
        Assert.Contains("lerp(2.6, 6.0, lifted)) * edgeSeen;", shader);
    }

    [Theory]
    [InlineData(2f, 1f, 1f)]
    [InlineData(10f, 0.84f, 0.92f)] // where one can still reach the blocks, nearly all of a joint stays
    [InlineData(100f, 0.35f, 0.50f)]
    public void TheJointsOfOpenGround_StayNearBy_AndCalmDownFarOut(float metres, float least, float most)
    {
        var level = Regex.Match(
            Read("Shaders", "NearSurface.hlsl"),
            @"float level = 1\.0 - (?<a>[0-9.]+) \* smoothstep\((?<b>[0-9.]+), (?<c>[0-9.]+), eyeDist\) - (?<d>[0-9.]+) \* smoothstep\((?<e>[0-9.]+), (?<f>[0-9.]+), eyeDist\);",
            RegexOptions.ExplicitCapture,
            TimeSpan.FromSeconds(5));
        Assert.True(level.Success);
        Assert.InRange(1f - (Of("a") * Smooth(Of("b"), Of("c"))) - (Of("d") * Smooth(Of("e"), Of("f"))), least, most);

        float Of(string name) => float.Parse(level.Groups[name].Value, CultureInfo.InvariantCulture);
        float Smooth(float from, float to)
        {
            float t = Math.Clamp((metres - from) / (to - from), 0f, 1f);
            return t * t * (3f - (2f * t));
        }
    }

    /// <summary>On Low and Potato all of this is 0, but behind a branch it still cost a fifth of a frame. There the blocks are drawn with
    /// a version of the shader whose compiler knows the zeros. The traced light is High's alone, and in the browser the zeros
    /// are built in, so neither is built with it.</summary>
    [Fact]
    public void LowAndPotato_DrawTheBlocksWithTheShortVersion()
    {
        Assert.Contains("#pragma multi_compile_fragment _ BBTS_PLAIN_BLOCKS", Read("Shaders", "BlockAtlas.shader"));
        Assert.Contains("#if defined(SHADER_API_GLES3) || defined(SHADER_API_WEBGPU) || defined(BBTS_PLAIN_BLOCKS)\n#define BBTS_FINE_SWITCH(type, name) static const type name = (type)0\n"
            + "#else\n#define BBTS_FINE_SWITCH(type, name) type name\n#endif", Read("Shaders", "DesktopSwitch.hlsl"));
        foreach (var (file, name) in new[]
        {
            ("AtmosphereCommon.hlsl", "float4, _Sc_LookEdge"), ("NearSurface.hlsl", "float4, _Sc_LookNear"), ("NearSurface.hlsl", "float, _Sc_LookNearFine"),
            ("LookSurface.hlsl", "float4, _Sc_LookGround"), ("BlockAtlas.shader", "float, _Sc_SpaceEdges"),
        })
        {
            Assert.Contains($"BBTS_FINE_SWITCH({name});", Read("Shaders", file));
        }

        string look = Read("Scripts", "GameLook.Near.cs");
        Assert.Contains("PlainBlocksKeyword = \"BBTS_PLAIN_BLOCKS\";", look);
        Assert.Contains("PlainBlocks => !FineLight && Application.platform != RuntimePlatform.WebGLPlayer;", look);
        Assert.Contains("keywords.IsEnabled(plain) && (browser || (traced.isValid && keywords.IsEnabled(traced)))", Read("Editor", "PlainBlocksShaderStripper.cs"));
    }

    [Fact]
    public void NearAndFarGround_WearTheSamePatches()
    {
        string near = Read("Shaders", "NearSurface.hlsl"), far = Read("Shaders", "FarTerrain.shader");
        Assert.Contains("BbtsNoise2(at / 37.0).x", near);
        Assert.Contains("BbtsNoise2(at.yx / 11.0 + 4.7).x", near);
        Assert.Contains("0.44 * (wide * 0.6 + small * 0.4 - 0.5)", near);
        Assert.Contains("BbtsNoise2(i.wp.xz / 37.0).x * 0.6 + BbtsNoise2(i.wp.zx / 11.0 + 4.7).x * 0.4", far);
        Assert.Contains("0.78 + 0.44 * patchy", far);

        // The place in the noise hangs on the block alone. Where it hung on the distance to the camera, the patches slid over the land.
        string place = near.Split('\n').Single(line => line.Contains("float2 at = wp.xz", StringComparison.Ordinal));
        Assert.Contains("(abs(up) > 0.6 ? 0.0 : wp.y)", place);
        Assert.DoesNotContain("near", place);
    }

    [Fact]
    public void TheOldGrain_DoesNotComeBackBehindTheRelief()
    {
        // The same grain as everywhere else, but each octave ends by the size of a pixel; by distance alone it stood as a ring round the player.
        const string mix = "return 1.0 + amount * (0.16 * mottle + 0.11 * fine - 0.10 * pore);";
        Assert.Contains(mix, Read("Shaders", "AtmosphereCommon.hlsl"));
        string near = Read("Shaders", "NearSurface.hlsl");
        Assert.Contains(mix, near);
        Assert.Contains("(BbtsValueNoise(p * 5.0) - 0.5) * BbtsNearFit(0.2, px)", near);
        Assert.Contains("(BbtsValueNoise(p * 37.0) - 0.5) * BbtsNearFit(0.027, px)", near);
        Assert.Contains("albedo *= BbtsNearGrain(i.wp - gN * 0.01, grain, eyeDist, nearWide);", Read("Shaders", "BlockAtlas.shader"));
    }

    [Fact]
    public void WornMetal_KeepsItsMeanGloss_AndNeverFlashes()
    {
        string near = Read("Shaders", "NearSurface.hlsl");
        Assert.Contains("(0.058 - 0.17 * smoothstep(0.42, 0.80, BbtsNoise2(p * 1.3 + 9.0).x)) * BbtsNearFit(0.77, px)", near); // its mean is 0, near and far
        Assert.Contains("clamp(gloss + change, min(gloss, 0.18), max(gloss, 0.80))", near);
    }

    [Fact]
    public void ThePaintersTiles_KeepTheirPicture()
    {
        string atlas = Read("Scripts", "BlockTextureAtlas.Surfaces.cs");
        Assert.Contains("byte drawn = _playerSlot[i] ? (byte)0 : _calmSlot[i] ? (byte)1 : (byte)255;", atlas); // the red channel every shader reads
        Assert.Contains("slot < cards.Length && !_playerSlot[slot]", atlas);
        Assert.Contains("BbtsPaintDesign() ? float4(0.0, 0.0, card.ba) : card", Read("Shaders", "BlockAtlas.shader"));
    }
}
