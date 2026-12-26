// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text.RegularExpressions;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The ground details after a tester's six reports on v2026.11.2 (the first build that drew them): tufts only on natural
/// soft ground (#3120, no pebbles), never on built cells (#3118, the server's edit runs reach ClientWorld), only under the
/// open sky (#3119), lit like the ground (#3120) and switchable (#3121). The Unity side is guarded as source text.
/// </summary>
public sealed class GroundScatterRulesTests
{
    private static string Read(params string[] parts)
        => File.ReadAllText(Path.Combine(new[] { ClientTestPaths.RepoRoot() }.Concat(parts).ToArray()));

    private static string Script(string file) => Read("client", "Assets", "BlocksBeyondTheStars", "Scripts", file);

    private static string Shader(string file) => Read("client", "Assets", "BlocksBeyondTheStars", "Shaders", file);

    [Theory]
    [InlineData("grass", GroundScatterRules.Tuft)]
    [InlineData("dirt", GroundScatterRules.Tuft)]
    [InlineData("mud", GroundScatterRules.Tuft)]
    [InlineData("sand", GroundScatterRules.None)]
    [InlineData("snow", GroundScatterRules.None)]
    [InlineData("stone", GroundScatterRules.None)]
    [InlineData("basalt", GroundScatterRules.None)]
    [InlineData("concrete", GroundScatterRules.None)]
    [InlineData(null, GroundScatterRules.None)]
    public void OnlySoftNaturalGround_GrowsTufts_ThePebblesAreGone(string? key, int expected)
        => Assert.Equal(expected, GroundScatterRules.TypeOf(key));

    [Theory]
    [InlineData(1f, false, true)]     // open sky, natural ground
    [InlineData(1f, true, false)]     // a built cell (#3118)
    [InlineData(0.55f, false, false)] // the shade floor up to six blocks under a roof (#3119)
    [InlineData(0.96f, false, false)] // a tunnel mouth: 24 of 25 columns open, its own covered
    [InlineData(0f, false, false)]    // a deep cave
    public void Accepts_OnlyNaturalCellsUnderTheOpenSky(float skylight, bool edited, bool expected)
        => Assert.Equal(expected, GroundScatterRules.Accepts(skylight, edited));

    private static ClientWorld World(ushort fill)
    {
        var w = new ClientWorld();
        w.SetCircumference(512);
        var blocks = new ushort[WorldConstants.BlocksPerChunk];
        Array.Fill(blocks, fill);
        var built = WorldConstants.LocalIndex(4, 5, 6);
        w.StoreChunk(new ChunkCoord(0, 0, 0), blocks, editRuns: new ushort[] { (ushort)built, 2 });
        return w;
    }

    [Fact]
    public void ClientWorld_RestoresTheEditRuns_AndMarksEveryLiveChange()
    {
        var world = World(3);
        Assert.True(world.TryGetChunk(new ChunkCoord(0, 0, 0), out var chunk));
        Assert.True(chunk.IsEditedLocal(WorldConstants.LocalIndex(4, 5, 6)));
        Assert.True(chunk.IsEditedLocal(WorldConstants.LocalIndex(5, 5, 6)));
        Assert.False(chunk.IsEditedLocal(WorldConstants.LocalIndex(6, 5, 6)));

        Assert.True(world.ApplyBlockChange(9, 9, 9, 7, out _)); // a placed block (or fallen snow)
        Assert.True(chunk.IsEditedLocal(WorldConstants.LocalIndex(9, 9, 9)));

        Assert.True(world.ApplyBlockChange(4, 5, 6, BlockId.AirValue, out _)); // mined
        Assert.False(chunk.IsEditedLocal(WorldConstants.LocalIndex(4, 5, 6)));
    }

    [Fact]
    public void TheEditRuns_TravelFromTheChunkMessage_ToTheMesher()
    {
        Assert.Contains("m.ShapeIndex, m.ShapeData, m.EditRuns, m.DugRuns);", Script("GameBootstrap.ChunkStreaming.cs")); // #4011: + the dug runs
        Assert.Contains("copy.CopyEditsFrom(src);", Script("GameBootstrap.ChunkStreaming.cs")); // the worker's chunk copy
        // The mesher hands the cell's edit flag to the ground detail (whatever else the call carries).
        var editFlag = new Regex(@"AddGroundDetail\(data, [^;]*chunk\.IsEditedLocal\(WorldConstants\.LocalIndex\(x, y, z\)\)[^;]*\);",
            RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
        Assert.Matches(editFlag, Script("ChunkMesher.cs"));
        Assert.Contains("GroundScatterRules.Accepts(skylight, edited)", Script("ChunkMesher.HighDetails.cs"));
        Assert.DoesNotContain("ScatterMinSkylight", Script("ChunkMesher.HighDetails.cs"));
    }

    [Fact]
    public void Tufts_AreLitLikeTheGround_AndThePebbleMeshIsGone()
    {
        string scatter = Script("GroundScatter.cs");
        Assert.DoesNotContain("BuildPebble", scatter);
        Assert.Contains("_props.SetVectorArray(ScatterLightId, lights);", scatter);
        Assert.Contains("data.ScatterLight.Add(", Script("ChunkMesher.HighDetails.cs"));
        Assert.Contains("view.Scatter.Setup(data.Scatter, data.ScatterLight);", Script("GameBootstrap.Meadow.cs"));

        string shader = Shader("ScatterLit.shader");
        Assert.Contains("#include \"MeadowLight.hlsl\"", shader);
        Assert.Contains("float3 tuft = ScatterBase(i.color)", shader);
        Assert.Contains("BbtsMeadowShade(tuft, i.wp, i.light.a, i.light.rgb,", shader);
        Assert.Equal(2, shader.Split("UNITY_DEFINE_INSTANCED_PROP(float4, _ScatterLight)").Length - 1); // both pipelines
    }

    /// <summary>Every chunk used to turn its tufts into matrices and a buffer on the graphics card, on every preset, though Low
    /// and Potato draw none and the growth in groups stands in for them above (25 000 instances uploaded, 0 drawn).</summary>
    [Fact]
    public void Tufts_BecomeInstances_OnlyWithTheirFirstDraw()
    {
        string scatter = Script("GroundScatter.cs");
        int setup = scatter.IndexOf("public void Setup(", StringComparison.Ordinal);
        int bake = scatter.IndexOf("private bool Bake()", StringComparison.Ordinal);
        Assert.True(setup > 0 && bake > setup);
        string hand = scatter.Substring(setup, bake - setup);
        Assert.DoesNotContain("Upload(", hand);
        Assert.DoesNotContain("ToArray()", hand);
        Assert.DoesNotContain("Collect(", hand);
        Assert.Contains("_points.AddRange(points);", hand); // a copy: the mesher's lists go back to the pool

        int draw = scatter.IndexOf("public void Draw()", StringComparison.Ordinal);
        int gate = scatter.IndexOf("UrpScenePost.Instance.Preset < QualityPreset.Medium", draw, StringComparison.Ordinal);
        int first = scatter.IndexOf("_tufts == null && !Bake()", draw, StringComparison.Ordinal);
        Assert.True(gate > draw && first > gate, "the preset's gate comes before the first draw makes the instances");
        Assert.Equal(2, scatter.Split("Bake()").Length - 1); // its own line and that one call
    }

    [Fact]
    public void TheGroundDetailsSwitch_IsSaved_AppliedLive_AndLocalized()
    {
        Assert.Contains("public bool GroundDetails = true;", Script("ClientSettings.cs"));
        Assert.Contains("GroundScatter.Enabled = GroundDetails;", Script("ClientSettings.cs"));
        Assert.Contains("L(\"ui.settings.ground_details\"), S.GroundDetails", ClientTestPaths.ScriptPartsText("UiSettings"));
        Assert.Contains("\"ui.settings.ground_details\":", Read("data", "locales", "en.json"));
        Assert.Contains("\"ui.settings.ground_details\":", Read("data", "locales", "de.json"));
    }
}
