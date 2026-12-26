// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>The soft glow of the growth forms (<see cref="GrowthGlow"/>): it follows the world's own glow level, and the shaders
/// know it by a range of the emission that nothing else uses.</summary>
public sealed class GrowthGlowTests
{
    private static readonly GameContent Content = ContentLoader.LoadFromDirectory(ClientTestPaths.DataDir());

    private static string ClientFile(params string[] parts)
        => File.ReadAllText(Path.Combine(new[] { ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars" }.Concat(parts).ToArray()));

    /// <summary>The client has no word from the server about it: what it works out must be what the generator planted by.</summary>
    [Fact]
    public void TheLevel_IsTheOneTheGeneratorPlantsBy()
    {
        var seen = new HashSet<GlowLevel>();
        foreach (string key in new[] { "jungle", "crystal" })
        {
            var planet = Content.GetPlanet(key)!;
            for (int i = 0; i < 40; i++)
            {
                long seed = 7000 + (i * 31);
                string body = "p" + i;
                var generator = new WorldGenerator(seed, Content);
                generator.SetWorldMode(WorldConstants.Circumference, false, null, body);
                var level = GrowthGlow.LevelOf(planet, seed, body, WorldDescription.CurrentTerrainGeneration);
                Assert.Equal(GlowRules.LevelFor(planet, generator.RosterSeed, WorldDescription.CurrentTerrainGeneration), level);
                Assert.True(key != "crystal" || level != GlowLevel.None, "a crystal world is never without glowing plants");
                seen.Add(level);
            }
        }

        Assert.Equal(4, seen.Count);
        Assert.Equal(GlowLevel.None, GrowthGlow.LevelOf(null, 1, "ship", WorldDescription.CurrentTerrainGeneration));
    }

    [Fact]
    public void AWorldWithoutGlowingPlants_HasNoGlowingGrowthForm_AndAFaintOneOnlyTheCrystal()
    {
        Assert.All(GrowthForms.Keys, key => Assert.Equal(0f, GrowthGlow.StrengthOf(key, GlowLevel.None)));
        Assert.Equal(new[] { GrowthForms.PrismClusterKey }, GrowthForms.Keys.Where(key => GrowthGlow.StrengthOf(key, GlowLevel.Low) > 0f));
        var all = new[] { GrowthForms.PrismClusterKey, GrowthForms.FingerCoralKey, GrowthForms.BlossomVineKey };
        foreach (var level in new[] { GlowLevel.Normal, GlowLevel.Luminous })
        {
            Assert.Equal(all, GrowthForms.Keys.Where(key => GrowthGlow.StrengthOf(key, level) > 0f));
            Assert.Equal(0f, GrowthGlow.StrengthOf("flora_crystal", level));
            Assert.Equal(0f, GrowthGlow.StrengthOf(null, level));
        }
    }

    /// <summary>The number says two things at once, how strongly a form shines and whether all of it does.</summary>
    [Fact]
    public void TheStrength_StaysInTheRangeTheShadersReadItFrom()
    {
        float before = 0f;
        foreach (var level in new[] { GlowLevel.Low, GlowLevel.Normal, GlowLevel.Luminous })
        {
            float crystal = GrowthGlow.StrengthOf(GrowthForms.PrismClusterKey, level);
            Assert.InRange(crystal, GrowthGlow.PartLimit + 0.005f, GrowthGlow.Limit - 0.005f); // the vertex colour has 255 steps
            Assert.True(crystal > before, "more glow on a world with more glowing plants");
            before = crystal;
            if (level == GlowLevel.Low)
            {
                continue;
            }

            foreach (string key in new[] { GrowthForms.FingerCoralKey, GrowthForms.BlossomVineKey })
            {
                float part = GrowthGlow.StrengthOf(key, level);
                Assert.InRange(part, 0.02f, GrowthGlow.PartLimit - 0.005f); // from 0.01 on the block shader sees a glow at all
                Assert.Equal(crystal, part * GrowthGlow.PartScale, 4);
            }
        }
    }

    [Fact]
    public void TheShaders_KnowTheSameNumbers()
    {
        string accent = ClientFile("Shaders", "FloraAccent.hlsl");
        Assert.Equal(GrowthGlow.Limit, Define(accent, "BBTS_SOFT_GLOW"));
        Assert.Equal(GrowthGlow.PartLimit, Define(accent, "BBTS_SOFT_GLOW_PART"));
        Assert.Equal(GrowthGlow.PartScale, Define(accent, "BBTS_SOFT_GLOW_PART_SCALE"));

        // By day the picture of a glowing form is treated like the one of a dark form.
        Assert.Contains("mode > 0.5 && mode < 1.5 ? " + GrowthGlow.Limit.ToString(CultureInfo.InvariantCulture) + " :",
            ClientFile("Shaders", "AtmosphereCommon.hlsl"), StringComparison.Ordinal);
    }

    private static float Define(string shader, string name)
        => Number(Regex.Match(shader, "#define " + name + " (?<n>[0-9.]+)", RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(5)));

    private static float Number(Match match) => float.Parse(match.Groups["n"].Value, CultureInfo.InvariantCulture);

    /// <summary>A plant whose own emission lay in the range would be taken for a growth form: it would lose its glow by day.</summary>
    [Fact]
    public void NoOtherPlant_GlowsInThatRange()
    {
        var table = Regex.Matches(ClientFile("Scripts", "ChunkMesher.cs"), "case \"flora_[a-z_]+\": return (?<n>[0-9.]+)f;", RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(5));
        Assert.True(table.Count > 5, "the mesher's emission table");
        Assert.All(table, m => Assert.True(Number(m) > GrowthGlow.Limit, m.Value));
        foreach (var block in Content.Blocks.Values.Where(b => b.Category == "flora"))
        {
            Assert.True(block.Emission is null or 0f || block.Emission > GrowthGlow.Limit, $"{block.Key} has the emission {block.Emission}");
        }
    }

    /// <summary>It is a look and no light: with a light or an emission of its own a form would also shine on worlds without glowing
    /// plants, by day, and onto the ground around it.</summary>
    [Fact]
    public void AGrowthForm_CarriesNoLightOfItsOwn()
    {
        foreach (string key in GrowthForms.Keys)
        {
            var block = Content.GetBlock(key);
            Assert.NotNull(block);
            Assert.True(block!.Emission is null or 0f, key);
            Assert.True(block.LightColor is null or 0, key);
        }
    }

    /// <summary>The shaders let the parts in the accent colour shine where a species has one, and the light tips where it has none
    /// (FloraAccent.hlsl, PlantBody.shader).</summary>
    [Fact]
    public void TheBlossomVine_HasAnAccentColour_AndTheCoralHasNone()
    {
        Assert.True(Content.GetBlock(GrowthForms.BlossomVineKey)!.Accent);
        Assert.False(Content.GetBlock(GrowthForms.FingerCoralKey)!.Accent);
    }

    /// <summary>The body, the far picture and a plant that grows back take the number from one place, and it is set with the
    /// world's other colours.</summary>
    [Fact]
    public void TheMesherAndTheRegrowingPlant_AskForTheGlowOfThisWorld()
    {
        string mesher = ClientFile("Scripts", "ChunkMesher.cs");
        int asked = mesher.IndexOf("emission = WithGrowthGlow(id, floraTint != null, emission);", StringComparison.Ordinal);
        int used = mesher.IndexOf("new Color(matR, matG, 0.9f, emission)", StringComparison.Ordinal);
        Assert.True(asked > 0 && used > asked, "before the crossed picture's colour is packed");
        Assert.Contains("ChunkMesher.UseGrowthGlow(Content, GrowthGlow.LevelOf(_floraPlanet, _worldSeed, LocationId, TerrainGeneration));",
            ClientFile("Scripts", "GameBootstrap.Environment.cs"), StringComparison.Ordinal);
        Assert.Contains("ChunkMesher.WithGrowthGlow(block, ", ClientFile("Scripts", "FloraGrowthFx.cs"), StringComparison.Ordinal);
    }
}
