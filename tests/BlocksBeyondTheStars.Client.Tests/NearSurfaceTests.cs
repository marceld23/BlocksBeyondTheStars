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
    [InlineData("salt", NearSurface.Sand)]
    [InlineData("scree", NearSurface.Sand)]
    [InlineData("snow", NearSurface.Snow)]
    [InlineData("ice", NearSurface.Ice)]
    [InlineData("dirt", NearSurface.Soil)]
    [InlineData("mud", NearSurface.Soil)]
    [InlineData("tainted_soil", NearSurface.Soil)]
    [InlineData("grass", NearSurface.Turf)]
    [InlineData("mycelium", NearSurface.Turf)]
    [InlineData("stone", NearSurface.Rock)]
    [InlineData("deepslate", NearSurface.Rock)]
    [InlineData("granite", NearSurface.Rock)]
    [InlineData("tainted_stone", NearSurface.Rock)]
    [InlineData("sandstone", NearSurface.LayeredRock)]
    [InlineData("red_rock", NearSurface.LayeredRock)]
    [InlineData("sulfur_stone", NearSurface.LayeredRock)]
    [InlineData("dripstone", NearSurface.LayeredRock)]
    [InlineData("basalt", NearSurface.CoarseRock)]
    [InlineData("bedrock", NearSurface.CoarseRock)]
    [InlineData("coral_rock", NearSurface.CoarseRock)]
    [InlineData("moss_stone", NearSurface.CoarseRock)]
    [InlineData("crystal", NearSurface.Crystal)]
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
    [InlineData("oil")]
    [InlineData("gas")]
    [InlineData("obsidian")]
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
        Assert.Contains("return abs(kind - BBTS_NEAR_PICTURE) < 0.5 || kind > BBTS_NEAR_COARSE_ROCK ? 0.0 : kind;", Read("Shaders", "NearSurface.hlsl"));
        Assert.Contains("worn = worn && held > 0.5 && card.g < 0.002;", Read("Shaders", "BlockAtlas.shader"));
    }

    /// <summary>The shader asks for the form only on faces that are natural to it (<c>BbtsLookNatural</c>): not on a mirror, on metal or on what
    /// glows. Obsidian had a form in the table and never one in the game.</summary>
    [Fact]
    public void EveryBlockWithAForm_HasAMaterialTheShaderTakesForNatural()
    {
        string mesher = Read("Scripts", "ChunkMesher.cs");
        string table = mesher[mesher.IndexOf("Vector2 BlockMaterialSlow(", StringComparison.Ordinal)..mesher.IndexOf("float BlockEmissionSlow(", StringComparison.Ordinal)];
        int seen = 0;
        foreach (var (key, def) in LoadContent().Blocks)
        {
            var form = NearSurfaceRules.Of(def);
            if (form is NearSurface.None or NearSurface.Picture or NearSurface.Ore or NearSurface.Ice or NearSurface.Crystal)
            {
                continue; // the last three are asked for by their own look
            }

            var row = Regex.Match(table, "case \"" + Regex.Escape(key) + "\":[^\n]*?new Vector2\\((?<gloss>\\d\\.\\d+)f, (?<metal>\\d\\.\\d+)f\\)", RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(5));
            float gloss = def.Gloss ?? (row.Success ? float.Parse(row.Groups["gloss"].Value, CultureInfo.InvariantCulture) : 0.05f);
            float metal = def.Metal ?? (row.Success ? float.Parse(row.Groups["metal"].Value, CultureInfo.InvariantCulture) : 0f);
            Assert.True(gloss <= 0.35f && metal <= 0f, $"{key}: {form}, but gloss {gloss} and metal {metal}");
            seen++;
        }

        Assert.True(seen > 20, $"only {seen} blocks with a form");
    }

    /// <summary>What ends with the form ends slowly: only its own lean may touch a crystal's inner light, or it jumps in a ring round the
    /// player.</summary>
    [Fact]
    public void ACrystalsLight_FollowsTheFormAlone()
    {
        string shader = Read("Shaders", "BlockAtlas.shader");
        Assert.Contains("nearGlow = clamp(1.0 + much * (0.35 * near.high - 0.9 * dot(lean, ", shader);
        Assert.Contains("at.x += rests && !wood && abs(gN.x) > 0.6 ? 0.83 : 0.0;", shader); // no mirrored picture at a corner
        Assert.Contains("much *= 1.0 - 0.5 * gem;", shader);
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
        Assert.Contains("if (_Sc_LookNear.x > 0.0 && i.leaf.x < 0.5)", shader);
        Assert.Contains("if (_Sc_LookNear.x > 0.0 && formed && formShown > 0.0)", shader);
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

    /// <summary>The plain of crystal was a sheet under clouds: its joints had no dark line at all, its clear and frosted areas ran on
    /// over the blocks, and its blocks had no form of their own. Everything that brings the blocks back hangs on <c>gem</c>, which is 0
    /// on Low, on Potato and in the browser.</summary>
    [Fact]
    public void ThePlainOfCrystal_ShowsItsBlocks_NearTheEyeOnly()
    {
        string shader = Read("Shaders", "BlockAtlas.shader");
        Assert.Contains("float share = ice ? 0.0 : crystal ? 2.2 * gem : lerp(", shader); // a cleft, on the plain alone: no wall of crystal gets one
        Assert.Contains("keep *= 1.0 - gem * lerp(0.10, 0.75, smoothstep(14.0, 45.0, eyeDist));", shader); // far out they were a raster
        Assert.Contains("ground = max(ground, 0.8 * gem);", shader); // no bright line beside the dark one
        Assert.Contains("calm *= 1.0 - 0.55 * gem * (1.0 - smoothstep(8.0, 26.0, eyeDist));", shader);

        // One answer for the whole block, from its place alone: an area whose place followed the camera would crawl along with the player.
        Assert.Contains("BbtsCrystalPlain(albedo, floor(i.wp.xz - gN.xz * 0.5) + 0.5, 1.0 - smoothstep(18.0, 50.0, eyeDist))", shader);
        string near = Read("Shaders", "NearSurface.hlsl");
        string plain = near[near.IndexOf("float4 BbtsCrystalPlain(", StringComparison.Ordinal)..];
        plain = plain[..plain.IndexOf("\n}", StringComparison.Ordinal)];
        Assert.Contains("BbtsNoise2(block * 0.13 + 17.0)", plain);
        Assert.Contains("0.24 * near * (BbtsHash2(block) - 0.5)", plain);
        Assert.Equal(2, Regex.Matches(plain, @"\bnear\b", RegexOptions.None, TimeSpan.FromSeconds(5)).Count); // the head and that one line
    }

    /// <summary>Snow is let off the limit that keeps pale ground below white — in white light. In a strongly coloured sun the tone curve
    /// washed the colour out of it, so there a part of the exemption goes; sand, which never had one, is not touched.</summary>
    [Fact]
    public void Snow_KeepsTheColourOfAStronglyColouredSun()
    {
        string look = Read("Shaders", "LookSurface.hlsl");
        Assert.Contains("white *= 1.0 - 0.35 * (1.0 - smoothstep(0.30, 0.65, min(lit.r, min(lit.g, lit.b)) / max(max(lit.r, max(lit.g, lit.b)), 1e-3)));", look);
        Assert.Contains("* (1.0 - 0.85 * white) *", look);
        Assert.Contains("BbtsPaleKnee(", Read("Shaders", "FarTerrain.shader")); // near and far land ask the same function: no seam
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

    /// <summary>On Low and Potato all of this is 0, but behind a branch it still cost a fifth of a frame. There the world is drawn with
    /// versions of its shaders whose compiler knows the zeros. The traced light is High's alone, and in the browser the zeros
    /// are built in, so neither is built with it.</summary>
    [Fact]
    public void LowAndPotato_DrawTheWorldWithTheShortVersion()
    {
        foreach (string shader in new[] { "BlockAtlas", "BlockAtlasTransparent", "LitColor", "FarTerrain", "Atmosphere", "Cloud" })
        {
            Assert.Single(Regex.Matches(Read("Shaders", shader + ".shader"), "#pragma multi_compile_fragment _ BBTS_PLAIN_BLOCKS( BBTS_MIDDLE_BLOCKS)?\n", RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(5)));
        }

        Assert.Contains("#if defined(SHADER_API_GLES3) || defined(SHADER_API_WEBGPU) || defined(BBTS_PLAIN_BLOCKS)\n#define BBTS_FINE_SWITCH(type, name) static const type name = (type)0\n"
            + "#else\n#define BBTS_FINE_SWITCH(type, name) type name\n#endif", Read("Shaders", "DesktopSwitch.hlsl"));
        foreach (var (file, name) in new[]
        {
            ("AtmosphereCommon.hlsl", "float4, _Sc_LookEdge"), ("NearSurface.hlsl", "float4, _Sc_LookNear"),
            ("LookSurface.hlsl", "float4, _Sc_LookGround"), ("BlockAtlas.shader", "float, _Sc_SpaceEdges"),
            ("BlockAtlas.shader", "float, _Sc_ScreenFx"), ("BlockAtlasTransparent.shader", "float, _Sc_ScreenFx"), ("FarTerrain.shader", "float, _Sc_ScreenFx"),
            ("Cloud.shader", "float, _Sc_ScreenFx"),
        })
        {
            Assert.Contains($"BBTS_FINE_SWITCH({name});", Read("Shaders", file));
        }

        string look = Read("Scripts", "GameLook.Near.cs");
        Assert.Contains("PlainBlocksKeyword = \"BBTS_PLAIN_BLOCKS\";", look);
        Assert.Contains("PlainBlocks => (FxKit.Preset < QualityPreset.Medium || LookProbe.FineBlocksOff) && Application.platform != RuntimePlatform.WebGLPlayer;", look);
        string tiers = Read("Scripts", "GameLook.Tiers.cs"); // with the preset itself, or the old version stays until the next frame of the world
        int configure = tiers.IndexOf("public static void ConfigureTier(", StringComparison.Ordinal);
        Assert.True(tiers.IndexOf("PublishPlainBlocks();", configure, StringComparison.Ordinal) > configure);
        Assert.Contains("(isPlain || isMiddle) && (browser || isTraced)", Read("Editor", "PlainBlocksShaderStripper.cs"));
    }

    /// <summary>#4886: Medium drew with High's shaders, whose parts for High were only switched off and still kept their registers. It has
    /// a version of its own, in which the compiler knows the zeros. A global that is not always 0 on Medium must not be in it, and
    /// High's version must stay the one without a keyword.</summary>
    [Fact]
    public void Medium_DrawsWithAVersionWithoutHighsParts()
    {
        foreach (string shader in new[] { "BlockAtlas", "BlockAtlasTransparent", "LitColor" })
        {
            Assert.Contains("#pragma multi_compile_fragment _ BBTS_PLAIN_BLOCKS BBTS_MIDDLE_BLOCKS\n", Read("Shaders", shader + ".shader"));
        }

        foreach (string shader in new[] { "FarTerrain", "Atmosphere", "Cloud" })
        {
            Assert.DoesNotContain("BBTS_MIDDLE_BLOCKS", Read("Shaders", shader + ".shader"));
        }

        Assert.Contains("#if defined(SHADER_API_GLES3) || defined(SHADER_API_WEBGPU) || defined(BBTS_PLAIN_BLOCKS) || defined(BBTS_MIDDLE_BLOCKS)\n"
            + "#define BBTS_HIGH_SWITCH(type, name) static const type name = (type)0\n#else\n#define BBTS_HIGH_SWITCH(type, name) type name\n#endif",
            Read("Shaders", "DesktopSwitch.hlsl"));
        var highs = Directory.EnumerateFiles(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Shaders"))
            .Where(f => f.EndsWith(".shader", StringComparison.Ordinal) || f.EndsWith(".hlsl", StringComparison.Ordinal))
            .SelectMany(f => Regex.Matches(File.ReadAllText(f), @"^\s*BBTS_HIGH_SWITCH\(\s*float4?\s*,\s*(?<v>\w+)\s*\)\s*;", RegexOptions.Multiline | RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(5)))
            .Select(m => m.Groups["v"].Value).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal);
        Assert.Equal(new[] { "_Sc_LampVoxel", "_Sc_LookNearFine", "_Sc_Relief", "_Sc_RoomProbe" }, highs);

        // Who sets them, and that it is on High alone.
        Assert.Contains("bool active = s != null && s.Preset == QualityPreset.High && DesktopClass;", Read("Scripts", "HighDetails.cs"));
        Assert.Contains("bool want = HighDetails.LampShadows && ", Read("Scripts", "LampVolume.cs"));
        Assert.Contains("bool want = HighDetails.RoomReflections && ", Read("Scripts", "RoomReflections.cs"));
        Assert.Contains("Shader.SetGlobalVector(RoomProbeId, Vector4.zero);", Read("Scripts", "LookPreviewLight.cs"));
        Assert.Contains("Shader.SetGlobalFloat(LookNearFineId, FxKit.Preset >= QualityPreset.High ? 1f : 0f);", Read("Scripts", "GameLook.Near.cs"));
    }

    [Fact]
    public void TheVersions_AreChosenWithThePreset_OneOrNone()
    {
        string look = Read("Scripts", "GameLook.Near.cs");
        Assert.Contains("MiddleBlocks => HighDetails.DesktopClass && FxKit.Preset == QualityPreset.Medium && !PlainBlocks && !LookProbe.MiddleBlocksOff;", look);
        int off = look.IndexOf("SetVersion(MiddleBlocksKeyword, middle, on: false);", StringComparison.Ordinal);
        Assert.InRange(off, 0, look.IndexOf("SetVersion(PlainBlocksKeyword, plain, on: true);", StringComparison.Ordinal));
        Assert.Contains("(isPlain && isMiddle) || ", Read("Editor", "PlainBlocksShaderStripper.cs"));
        string prewarm = Read("Scripts", "ShaderPrewarm.cs"); // or the first world stutters while the version is compiled
        Assert.Contains("if (middle) keywords.Add(GameLook.MiddleBlocksKeyword);", prewarm);
        Assert.Contains("HighDetails.DesktopClass && FxKit.Preset < QualityPreset.High && !LookProbe.MiddleBlocksOff && System.Array.IndexOf(PlainShaders, shader) >= 0;", prewarm);
    }

    /// <summary>A lake's image of the shore is marched for on every pixel, also where it then counts for nothing. Medium leaves it out
    /// there, as the sea does; High's way stays as it was.</summary>
    [Fact]
    public void ALakeOnMedium_SearchesNoImageThatIsNotSeen()
    {
        string water = Read("Shaders", "BlockAtlasTransparent.shader");
        Assert.Contains(
            "                    steps = dive ? 0 : steps;\n                    #ifdef BBTS_MIDDLE_BLOCKS\n                    steps = shoreSeen * mirror > 0.004 ? steps : 0;", water);
        Assert.Single(Regex.Matches(water, "#ifdef BBTS_MIDDLE_BLOCKS", RegexOptions.None, TimeSpan.FromSeconds(5)));
    }

    /// <summary>What gives nothing on a pixel is left out by a real branch, on every tier: the lamps where no lamp's light reaches, the
    /// sun's shadow on a face turned away from it or behind the last cascade, the grain below the size of a pixel, a lamp that is off.</summary>
    [Theory]
    [InlineData("BlockAtlas.shader", "if (max(i.bl.r, max(i.bl.g, i.bl.b)) > 0.0 || _Sc_LookGlowHaze.a > 0.0)")]
    [InlineData("BlockAtlas.shader", "if (beyond < 1.0)")]
    [InlineData("Headlamp.hlsl", "if (_Sc_LampColor.a <= 0.5 && _Sc_RLampCount < 1.0)")]
    [InlineData("NearSurface.hlsl", "BbtsNearFit(0.2, px)")]
    [InlineData("WaterSurface.hlsl", "continue; // outside the circle around its card")]
    [InlineData("FarTerrain.shader", "if (high > 0.0)")]
    public void WhatGivesNothingOnAPixel_IsNotWorkedOut(string file, string rule)
        => Assert.Contains(rule, Read("Shaders", file));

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
