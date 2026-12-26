// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4710: a vent wears the ground of every world type there is, and never a building block.</summary>
public sealed class VentGroundRulesTests
{
    private static readonly HashSet<string> Surfaces = VentGroundRules.WorldSurfaces(TestContent.Shared);

    private static BlockDefinition Block(string key) => TestContent.Shared.Blocks[key];

    [Fact]
    public void EveryWorldTypesSurface_CanBeWorn()
    {
        var refused = new List<string>();
        foreach (var planet in TestContent.Shared.Planets.Values.Where(p => !p.Void))
        {
            foreach (string key in planet.Biomes.Select(b => b.SurfaceBlock).Append(planet.SurfaceBlock).Distinct(StringComparer.Ordinal))
            {
                var def = TestContent.Shared.GetBlock(key);
                if (!VentGroundRules.MayWear(def, Surfaces) || !WalkThroughBlocks.CubeHasCollider(key, def!.Liquid))
                {
                    refused.Add($"{planet.Key}: {key}");
                }
            }
        }

        Assert.True(refused.Count == 0, "a vent on these grounds would wear the block below: " + string.Join(", ", refused));
        Assert.True(Surfaces.Count >= 20);
    }

    [Theory]
    [InlineData("crystal")]
    [InlineData("carbon")]
    public void AnOreThatIsAWorldsGround_IsWorn(string key)
    {
        Assert.Equal("ore", Block(key).Category);
        Assert.Contains(key, Surfaces);
        Assert.True(VentGroundRules.MayWear(Block(key), Surfaces));
        Assert.True(VentGroundRules.OnlyNatural(Block(key)), "a placed one beside a vent in a meadow would be worn");
        Assert.False(VentGroundRules.OnlyNatural(Block("grass")));
    }

    [Theory]
    [InlineData("iron_ore")]
    [InlineData("water")]
    [InlineData("lava")]
    [InlineData("geyser_vent")]
    [InlineData("broken_machine")]
    public void OtherOres_Liquids_AndPictures_AreNot(string key)
        => Assert.False(VentGroundRules.MayWear(Block(key), Surfaces));

    [Fact]
    public void BuildingBlocks_AreNever()
    {
        var all = new HashSet<string>(TestContent.Shared.Blocks.Keys, StringComparer.Ordinal); // even if a world were paved with them
        Assert.DoesNotContain(TestContent.Shared.Blocks.Values, b => b.Category == "building" && VentGroundRules.MayWear(b, all));
        Assert.False(VentGroundRules.MayWear(null, all));
    }

    /// <summary>A soft living ground has dirt below it; every other surface is itself all the way down.</summary>
    [Fact]
    public void TheOpening_IsOfEarth_UnderPlantsOnly()
    {
        foreach (string key in Surfaces)
        {
            var def = Block(key);
            bool cover = def.RequiredTool == ToolKind.None && (key.Contains("grass", StringComparison.Ordinal)
                || key.Contains("moss", StringComparison.Ordinal) || key.Contains("mycel", StringComparison.Ordinal));
            Assert.Equal(cover ? "dirt" : key, VentGroundRules.OpeningOf(key));
            Assert.NotNull(TestContent.Shared.GetBlock(VentGroundRules.OpeningOf(key)));
        }
    }
}
