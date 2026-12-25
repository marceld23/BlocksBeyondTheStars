// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Globalization;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// Source guards for the living ground (LOOK.md §5): the growth in groups runs through the grass clumps' own draws and
/// gives the even sprinkle back when it is off, and grass, flowers and plants part for walkers by one function in every pass.
/// </summary>
public sealed class LivingGroundWiringTests
{
    private static string Read(string folder, string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", folder, file)).Replace("\r\n", "\n", StringComparison.Ordinal);

    [Fact]
    public void TheMesher_RecordsTheGroups_AndThePoolForgetsThem()
    {
        string mesher = Read("Scripts", "ChunkMesher.cs");
        Assert.Contains("AddGroundGrowth(data, traits, chunk, worldBlock, worldDug, worldEdited, floraTint, id,", mesher);
        Assert.Contains("GrowthCells.Clear();", mesher); // a pooled buffer never hands a chunk the groups of another
        Assert.Contains("GroundScatterRules.Accepts(skylight, edited)", Read("Scripts", "ChunkMesher.GroundGrowth.cs"));
        Assert.Contains("GroundGrowthRules.IsLakeIce(ground,", Read("Scripts", "ChunkMesher.GroundGrowth.cs"));
    }

    /// <summary>A house of stone and a pit are known by the stored edits alone, on both sides of a chunk border.</summary>
    [Fact]
    public void TheGroundBesideAHouse_AndTheFloorOfAPit_StayBare()
    {
        string growth = Read("Scripts", "ChunkMesher.GroundGrowth.cs");
        Assert.Contains("return Edited(x, y, z) ? GroundGrowthRules.AsPlaced(what) : what;", growth);
        Assert.Contains("!around.Dug(wx, wy + 1, wz)", growth);
        string mesher = Read("Scripts", "ChunkMesher.cs");
        Assert.Contains("EditedFn = Edited;", mesher);
        Assert.Contains("ch.IsEditedLocal(WorldConstants.LocalIndex(wx & 15, wy & 15, wz & 15))", mesher);
        Assert.Contains("worldEdited: Hood.EditedFn", Read("Scripts", "GameBootstrap.ChunkStreaming.cs"));
    }

    /// <summary>Off = the even cover, the full meadow and the tufts, as they were; the two never stand on one ground.</summary>
    [Fact]
    public void TheGroups_TakeThePlaceOfTheEvenSprinkle()
    {
        string clumps = Read("Scripts", "GrassClumps.cs");
        Assert.Contains("var (clumps, tall) = groups ? MeadowAt(wx, wz, density) : (density, 1f);", clumps);
        Assert.Contains("ShowGrowth(pos, apart);", clumps);
        Assert.Contains("if (!groups)\n            {\n                BuildScrub(current);", clumps);
        Assert.Contains("Enabled && !GameLook.Growth", Read("Scripts", "GroundScatter.cs"));
        string look = Read("Scripts", "GameLook.Growth.cs");
        Assert.Contains("!GrowthOff && GroundScatter.Enabled && GroundCover && GrassRangeNow > 0f", look); // the player's own switch too
        string probe = Read("Scripts", "LookProbe.cs");
        Assert.Contains("case \"growth\": GameLook.GrowthOff = true; return true;", probe);
        Assert.Contains("case \"push\": GameLook.PushOff = true; return true;", probe);
    }

    /// <summary>The groups of all chunks are drawn together, and their buffers on the graphics card go with the last chunk: a
    /// field that outlives the world has nobody to clear it.</summary>
    [Fact]
    public void TheField_IsFedByTheChunks_AndLetsItsBuffersGo()
    {
        string clumps = Read("Scripts", "GrassClumps.cs");
        Assert.Contains("GrowthField.Join();", clumps);
        Assert.Contains("GrowthField.Leave();", clumps.Substring(clumps.IndexOf("private void OnDestroy()", StringComparison.Ordinal)));
        Assert.Contains("GrowthField.Tick();", Read("Scripts", "GrassClumps.Growth.cs"));
        string field = Read("Scripts", "GrassClumps.GrowthField.cs");
        Assert.Contains("GameLook.AdaptGrowthRange(_count)", field); // the budget sees what is really submitted
        Assert.Contains("Strip(m.m03) + (Strip(m.m23) * Across)", field); // squares of the land: boxes that meet at the camera are never culled
        Assert.Contains("batch.Release()", field);
    }

    /// <summary>Two materials share one shader: the things never draw the foot's pass, the foot never draws the things', even
    /// where a pass cannot be switched off by its name.</summary>
    [Fact]
    public void TheDarkFoot_IsAPassOfItsOwn_OnHighOnly()
    {
        string shader = Read("Shaders", "GrassClump.shader");
        Assert.Contains("\"LightMode\" = \"SRPDefaultUnlit\"", shader);
        Assert.Contains("if (grow < 0.03 || _BbtsFoot > 0.5)", shader);
        Assert.Contains("if (grow < 0.03 || _BbtsFoot < 0.5)", shader);
        Assert.Contains("SetShaderPassEnabled(FootPass, false)", Read("Scripts", "GrassClumps.cs"));
        string field = Read("Scripts", "GrassClumps.GrowthField.cs");
        Assert.Contains("private const string FootPass = \"SRPDefaultUnlit\";", field);
        Assert.Contains("SetFloat(\"_BbtsFoot\", 1f)", field);
        Assert.Contains("GrowthFootRangeNow => GrowthThin ? 0f", Read("Scripts", "GameLook.Growth.cs"));
    }

    /// <summary>One function beside the wind, in the vertex step every pass shares: a shadow or a depth that did not part with
    /// its blade would show as a dark outline.</summary>
    [Theory]
    [InlineData("GrassClump.shader")]
    [InlineData("MeadowFlowerCommon.hlsl")]
    [InlineData("PlantBody.shader")]
    public void TheSharedVertexStep_AsksWhoWalksThere(string file)
    {
        string shader = Read("Shaders", file);
        Assert.Contains("#include \"GroundPush.hlsl\"", shader);
        Assert.Equal(1, shader.Split("BbtsGroundPush(").Length - 1);
        Assert.True(shader.IndexOf("BbtsGroundPush(", StringComparison.Ordinal) > shader.IndexOf("BbtsWindSway(", StringComparison.Ordinal));
    }

    [Fact]
    public void EveryPassOfAPlantBody_TakesItsPositionFromOnePlace()
    {
        string shader = Read("Shaders", "PlantBody.shader");
        int position = shader.IndexOf("bool BbtsBodyPosition(", StringComparison.Ordinal);
        int push = shader.IndexOf("BbtsGroundPush(", StringComparison.Ordinal);
        int next = shader.IndexOf("bool BbtsBodyIsNear(", StringComparison.Ordinal);
        Assert.InRange(push, position, next);
        Assert.Equal(3, shader.Split("BbtsBodyPosition(").Length - 1); // its own line, the picture and depth, the shadow
        Assert.Contains("BbtsGroundPush(pivot, root.y, runsOn ? 0.0 : bend,", shader); // kelp and vines are stacked bodies: they would tear at the joints
    }

    /// <summary>The colours of the growth: a splinter of a crystal block keeps the crystal's colour, a lump of snow does not outshine the
    /// snow, and a glow added after the haze is dimmed by it.</summary>
    [Fact]
    public void TheGrowth_KeepsToTheLightAndColourOfItsGround()
    {
        string shader = Read("Shaders", "GrassClump.shader");
        Assert.Contains("i.tone.b * (1.0 - i.accent.a) * (1.0 - i.hold.y)", shader);
        Assert.Contains("lerp(ground, BbtsPaleGround(ground, held), growth)", shader); // the ground gives a part of a high sun away; so do tufts and stones
        Assert.Contains("lerp(1.0, apart, growth * (1.0 - plain))", shader); // set off from its ground, but snow stays snow
        Assert.Contains("lerp(0.70, lerp(1.34, 1.05, i.hold.z),", shader);
        int hazed = shader.IndexOf("BbtsMeadowShadeAt(", StringComparison.Ordinal);
        int dimmed = shader.IndexOf("rest *= 1.0 - BbtsHaze(i.wp, i.main.a, 1.0).a;", StringComparison.Ordinal);
        Assert.InRange(dimmed, hazed, shader.IndexOf("col += i.accent.rgb", StringComparison.Ordinal));
    }

    [Fact]
    public void TheWalkers_AreFilledOnceAFrame_AndTheShaderAsksForAsMany()
    {
        Assert.Contains("GroundPush.Tick(this, cam,", Read("Scripts", "GameBootstrap.Detail.cs"));
        Assert.Contains("#define BBTS_PUSHERS " + GroundPushMax(), Read("Shaders", "GroundPush.hlsl"));
        Assert.Contains("#if defined(SHADER_API_GLES3) || defined(SHADER_API_WEBGPU)", Read("Shaders", "GroundPush.hlsl")); // not in a browser
    }

    private static string GroundPushMax()
    {
        const string mark = "public const int Max = ";
        string source = Read("Scripts", "GroundPush.cs");
        int at = source.IndexOf(mark, StringComparison.Ordinal) + mark.Length;
        return int.Parse(source.AsSpan(at, source.IndexOf(';', at) - at), CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>The older clumps carry zeros in the two spare numbers, so their picture is the one they had.</summary>
    [Fact]
    public void TheGrassClumps_StayOnTheirOwnPath()
    {
        string clumps = Read("Scripts", "GrassClumps.cs");
        Assert.Contains("var light = new Vector4(bl.x, bl.y, bl.z, 0f);", clumps);
        Assert.Contains("var accentV = new Vector4(accent.r, accent.g, accent.b, 0f);", clumps);
        string shader = Read("Shaders", "GrassClump.shader");
        Assert.Contains("float growth = step(0.5, accent.a), body = step(1.5, accent.a);", shader);
        Assert.Contains("float reach = lerp(_Sc_LookGrass.x, lerp(_Sc_LookGrowth.x, _Sc_LookGrowth.y, early), growth);", shader);
    }
}
