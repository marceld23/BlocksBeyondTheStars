// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The living ground (LOOK.md §5): small growth stands in groups where things gather, never on or beside something built,
/// never as tall as a plant one can collect, and dead worlds get stones only.
/// </summary>
public sealed class GroundGrowthRulesTests
{
    private const int Field = 220; // blocks: some 1600 patches
    private const int Around = WorldConstants.Circumference;

    private static readonly uint[] BothSpreads = { 0u, uint.MaxValue };

    /// <summary>A flat floor of one kind at height 0 with single cells set on it.</summary>
    private sealed class Land : IGrowthWorld
    {
        private readonly Dictionary<(int X, int Y, int Z), GrowthBeside> _cells = new();

        public GrowthBeside this[int x, int y, int z]
        {
            get => At(x, y, z);
            set => _cells[(x, y, z)] = value;
        }

        public GrowthBeside At(int x, int y, int z)
            => _cells.TryGetValue((x, y, z), out var cell) ? cell : y <= 0 ? GrowthBeside.Ground : GrowthBeside.Open;
    }

    [Theory]
    [InlineData("grass", GrowthGround.Grass)]
    [InlineData("mud", GrowthGround.Earth)]
    [InlineData("sand", GrowthGround.Sand)]
    [InlineData("stone", GrowthGround.Rock)]
    [InlineData("red_sand", GrowthGround.Barren)]
    [InlineData("ice", GrowthGround.Ice)]
    [InlineData("carbon", GrowthGround.Rock)]
    [InlineData("tainted_soil", GrowthGround.Ash)]
    [InlineData("crystal", GrowthGround.Crystal)]
    [InlineData("concrete", GrowthGround.None)]
    [InlineData("wood_planks", GrowthGround.None)]
    [InlineData("hydro_tray", GrowthGround.None)]
    [InlineData("iron_ore", GrowthGround.None)]
    [InlineData(null, GrowthGround.None)]
    public void OnlyNaturalGround_GrowsSomething(string? key, GrowthGround expected)
        => Assert.Equal(expected, GroundGrowthRules.GroundOf(key));

    [Theory]
    [InlineData("air", false, GrowthBeside.Open)]
    [InlineData("tree_leaves", true, GrowthBeside.Open)]
    [InlineData("wood_log", true, GrowthBeside.Trunk)]
    [InlineData("giant_log", true, GrowthBeside.Trunk)]
    [InlineData("flora_glowcap", true, GrowthBeside.GlowPlant)]
    [InlineData("flora_crystal", true, GrowthBeside.Crystal)]
    [InlineData("flora_daisy", false, GrowthBeside.Plant)]
    [InlineData("copper_ore", true, GrowthBeside.Ground)]
    [InlineData("water", false, GrowthBeside.Water)]
    [InlineData("lava", true, GrowthBeside.Lava)]
    [InlineData("concrete", true, GrowthBeside.Built)]
    [InlineData("rail_stop", true, GrowthBeside.Built)]
    public void ANeighbour_IsWhatItLooksLike(string key, bool solid, GrowthBeside expected)
        => Assert.Equal(expected, GroundGrowthRules.BesideOf(key, solid));

    [Fact]
    public void BesideAnythingBuilt_TheGroundStaysBare()
    {
        var wall = new Land { [1, 1, 0] = GrowthBeside.Built };
        var path = new Land { [0, 0, -1] = GrowthBeside.Built };
        Assert.False(GroundGrowthRules.Read(wall, 0, 0, 0, out _));
        Assert.False(GroundGrowthRules.Read(path, 0, 0, 0, out _));
        Assert.True(GroundGrowthRules.Read(new Land(), 0, 0, 0, out var open));
        Assert.Equal(GrowthAnchors.None, open.Anchors);
    }

    /// <summary>A house of plain stone, a log cabin, a street of ice and a town's crystal lantern are made of the blocks of a cliff,
    /// a tree and a cave: only the stored edit tells them apart.</summary>
    [Theory]
    [InlineData("stone")]
    [InlineData("sandstone")]
    [InlineData("ice")]
    [InlineData("wood_log")]
    [InlineData("crystal")]
    [InlineData("concrete")]
    public void WhatSomebodyPlaced_IsBuilt_WhateverItIsMadeOf(string key)
    {
        var placed = GroundGrowthRules.AsPlaced(GroundGrowthRules.BesideOf(key, solid: true));
        Assert.Equal(GrowthBeside.Built, placed);
        Assert.False(GroundGrowthRules.Read(new Land { [1, 1, 0] = placed }, 0, 0, 0, out _));
    }

    /// <summary>A plant that grew back after somebody picked it and water that ran on are stored edits as well; nobody built them.</summary>
    [Theory]
    [InlineData("flora_daisy", GrowthBeside.Plant)]
    [InlineData("flora_glowcap", GrowthBeside.GlowPlant)]
    [InlineData("water", GrowthBeside.Water)]
    [InlineData("lava", GrowthBeside.Lava)]
    [InlineData("tree_leaves", GrowthBeside.Open)]
    public void WhatCameByItself_StaysNature(string key, GrowthBeside expected)
        => Assert.Equal(expected, GroundGrowthRules.AsPlaced(GroundGrowthRules.BesideOf(key, solid: false)));

    [Fact]
    public void ACliff_ATree_AndACrystal_DrawTheGroupTowardThem()
    {
        var cliff = new Land { [1, 1, 0] = GrowthBeside.Ground, [1, 2, 0] = GrowthBeside.Ground };
        Assert.True(GroundGrowthRules.Read(cliff, 0, 0, 0, out var foot));
        Assert.Equal(GrowthAnchors.Foot | GrowthAnchors.Cliff, foot.Anchors);
        Assert.True(foot.TowardX > 0.9f && foot.TowardZ == 0f);
        Assert.Equal((1, 1, 0), (foot.StuffX, foot.StuffY, foot.StuffZ));

        var tree = new Land { [-1, 1, -1] = GrowthBeside.Trunk }; // a trunk at the corner counts too
        Assert.True(GroundGrowthRules.Read(tree, 0, 0, 0, out var root));
        Assert.Equal(GrowthAnchors.Tree, root.Anchors);
        Assert.True(root.TowardX < 0f && root.TowardZ < 0f);

        // The rarest thing lends the colours: a crystal before the rock it stands at.
        var gem = new Land { [1, 1, 0] = GrowthBeside.Ground, [0, 1, 1] = GrowthBeside.Crystal };
        Assert.True(GroundGrowthRules.Read(gem, 0, 0, 0, out var shards));
        Assert.Equal((0, 1, 1), (shards.StuffX, shards.StuffY, shards.StuffZ));
        Assert.Equal(GrowthKind.Shard, GroundGrowthRules.KindAt(GrowthGround.Rock, shards.Anchors, 0, 0u, alive: true));
    }

    /// <summary>A floor of crystal wears its splinters; the top of a pillar, a real crystal one collects, stays as it is.</summary>
    [Fact]
    public void ACrystalFloor_GrowsSplinters_ALonePillarNothing()
    {
        var floor = new Land();
        for (int side = -1; side <= 1; side += 2)
        {
            floor[side, 0, 0] = GrowthBeside.Crystal;
            floor[0, 0, side] = GrowthBeside.Crystal;
        }

        Assert.True(GroundGrowthRules.Read(floor, 0, 0, 0, out var site, GrowthGround.Crystal));
        Assert.Equal(GrowthAnchors.None, site.Anchors); // more of the same ground is nothing to lean on
        Assert.False(GroundGrowthRules.Read(new Land(), 0, 0, 0, out _, GrowthGround.Crystal));
        Assert.Contains(GroundGrowthRules.KindAt(GrowthGround.Crystal, site.Anchors, 1, 0u, alive: true), new[] { GrowthKind.Shard, GrowthKind.Chips });
    }

    /// <summary>A frozen lake looks like water: nothing stands on it. A glacier is ground.</summary>
    [Theory]
    [InlineData("ice", "water", "water", true)]
    [InlineData("ice", "sand", "stone", true)] // over its bed near the shore
    [InlineData("ice", "ice", "water", true)]
    [InlineData("ice", "ice", "ice", false)]
    [InlineData("snow", "ice", "water", false)]
    public void TheIceOfALake_StaysBare_AGlacierDoesNot(string key, string below, string deeper, bool lake)
        => Assert.Equal(lake, GroundGrowthRules.IsLakeIce(GroundGrowthRules.GroundOf(key), GroundGrowthRules.GroundOf(below), GroundGrowthRules.GroundOf(deeper)));

    [Fact]
    public void AShore_IsWaterBeside_OrOneBlockBelow_AndADropIsAnEdge()
    {
        var level = new Land { [1, 0, 0] = GrowthBeside.Water };
        var below = new Land { [1, 0, 0] = GrowthBeside.Open, [1, -1, 0] = GrowthBeside.Water };
        var drop = new Land { [1, 0, 0] = GrowthBeside.Open, [1, -1, 0] = GrowthBeside.Open };
        GroundGrowthRules.Read(level, 0, 0, 0, out var pond);
        GroundGrowthRules.Read(below, 0, 0, 0, out var beach);
        GroundGrowthRules.Read(drop, 0, 0, 0, out var edge);
        Assert.Equal(GrowthAnchors.Shore, pond.Anchors);
        Assert.Equal(GrowthAnchors.Shore, beach.Anchors);
        Assert.Equal(GrowthAnchors.Edge, edge.Anchors);
        Assert.Equal(1, edge.OpenSides);
    }

    /// <summary>The point of the whole thing: groups with calm ground between them, not an even sprinkle.</summary>
    [Fact]
    public void FreeGround_IsMostlyCalm_AndWhatGrowsStandsInGroups()
    {
        int grown = 0, pairs = 0;
        for (int x = 0; x < Field; x++)
        {
            for (int z = 0; z < Field; z++)
            {
                if (GroundGrowthRules.LevelAt(x, z, GrowthAnchors.None, Around) > 0)
                {
                    grown++;
                    pairs += GroundGrowthRules.LevelAt(x + 1, z, GrowthAnchors.None, Around) > 0 ? 1 : 0;
                }
            }
        }

        double share = grown / (double)(Field * Field);
        Assert.InRange(share, 0.14, 0.25);
        Assert.True(pairs / (double)grown > 0.6, "a cell of a group has its neighbour in the group");
    }

    /// <summary>Wherever somebody stands on open ground there is a real group within a few steps, not only at rocks and trees: from
    /// two of three critics' pictures nobody saw one.</summary>
    [Fact]
    public void OnOpenGround_TheNextGroupIsNear()
    {
        int places = 0, met = 0;
        for (int x = 12; x < Field; x += 9)
        {
            for (int z = 12; z < Field; z += 9)
            {
                places++;
                met += HasGroupWithin(x, z, 9) ? 1 : 0;
            }
        }

        Assert.True(met > places * 0.97, $"{met} of {places}");
    }

    private static bool HasGroupWithin(int x, int z, int reach)
    {
        for (int dx = -reach; dx <= reach; dx++)
        {
            for (int dz = -reach; dz <= reach; dz++)
            {
                if ((dx * dx) + (dz * dz) <= reach * reach && GroundGrowthRules.LevelAt(x + dx, z + dz, GrowthAnchors.None, Around) > 1)
                {
                    return true;
                }
            }
        }

        return false;
    }

    [Theory]
    [InlineData(GrowthAnchors.Edge, 0.12, 0.45)]
    [InlineData(GrowthAnchors.Edge | GrowthAnchors.Foot, 0.20, 0.50)] // a slope of steps one block wide keeps calm steps
    [InlineData(GrowthAnchors.Foot, 0.30, 0.60)]
    [InlineData(GrowthAnchors.Foot | GrowthAnchors.Cliff, 0.45, 0.85)]
    [InlineData(GrowthAnchors.Tree, 0.50, 0.90)]
    [InlineData(GrowthAnchors.Crystal, 0.75, 1.0)]
    public void WhereThingsGather_MoreGrows(GrowthAnchors anchors, double least, double most)
    {
        int grown = 0;
        for (int x = 0; x < Field; x++)
        {
            for (int z = 0; z < Field; z++)
            {
                grown += GroundGrowthRules.LevelAt(x, z, anchors, Around) > 0 ? 1 : 0;
            }
        }

        Assert.InRange(grown / (double)(Field * Field), least, most);
    }

    [Fact]
    public void NothingIsAsTallAsAPlantToCollect_AndNothingLeavesItsCell()
    {
        foreach (var ground in Enum.GetValues<GrowthGround>())
        {
            for (int a = 0; a < 256 && ground != GrowthGround.None; a++)
            {
                var site = new GrowthSite { Anchors = (GrowthAnchors)a, TowardX = 1f, OpenSides = a & 15 };
                for (uint hash = 0; hash < 40; hash++)
                {
                    int level = 1 + (int)(hash % 3);
                    var item = GroundGrowthRules.ItemAt(ground, site, level, (int)(hash % 5), hash * 2654435761u, alive: true, default);
                    Assert.InRange(item.Height, 0.01f, GroundGrowthRules.MaxHeight + 1e-4f);
                    Assert.InRange(item.X, -0.421f, (site.OpenSides & 1) != 0 ? 0.331f : 0.421f);
                    Assert.InRange(item.Z, -0.421f, (site.OpenSides & 4) != 0 ? 0.331f : 0.421f);
                    Assert.InRange(item.Foot, 0.03f, 0.45f);
                    Assert.True((site.OpenSides & 1) == 0 || item.X + item.Foot <= 0.5001f, "a dark foot hangs over the edge");
                    Assert.True((site.OpenSides & 8) == 0 || item.Z - item.Foot >= -0.5001f, "a dark foot hangs over the edge");
                }
            }
        }
    }

    /// <summary>What makes a heap of small things one group: tall in the middle, low at the rim, and the middle is what one sees from
    /// afar.</summary>
    [Fact]
    public void AGroup_StandsHighInItsHeart_AndLowAtItsRim()
    {
        float heart = 0f, rim = 0f;
        for (uint i = 0; i < 400; i++)
        {
            uint hash = i * 2654435761u;
            var tall = GroundGrowthRules.ItemAt(GrowthGround.Grass, default, GroundGrowthRules.MaxLevel, 0, hash, alive: true, default);
            var low = GroundGrowthRules.ItemAt(GrowthGround.Grass, default, 1, 0, hash, alive: true, default);
            heart += tall.Height;
            rim += low.Height;
            Assert.True(tall.Far && !low.Far);
            Assert.False(GroundGrowthRules.ItemAt(GrowthGround.Grass, default, GroundGrowthRules.MaxLevel, 1, hash, alive: true, default).Far); // one a cell
            Assert.NotEqual(GrowthKind.Stone, GroundGrowthRules.KindAt(GrowthGround.Grass, GrowthAnchors.Foot, 0, hash, alive: true, rim: true));
        }

        Assert.True(heart > rim * 1.4f, $"heart {heart / 400f}, rim {rim / 400f}");
    }

    [Fact]
    public void ABrokenEdge_CarriesNothingInTheAir()
    {
        var notch = new TopNotch(2, 5, 0, 8, 8, 5); // the outer three eighths at +X are gone
        var site = new GrowthSite { Anchors = GrowthAnchors.Edge, OpenSides = 1 };
        for (uint hash = 0; hash < 500; hash++)
        {
            var item = GroundGrowthRules.ItemAt(GrowthGround.Grass, site, 3, (int)(hash % 5), hash * 2654435761u, alive: true, notch);
            Assert.False(notch.Covers(item.X, item.Z, 0f));
        }
    }

    [Fact]
    public void ADeadWorld_AndMars_GrowStonesOnly()
    {
        foreach (var ground in Enum.GetValues<GrowthGround>().Where(g => g != GrowthGround.None))
        {
            for (int a = 0; a < 256; a++)
            {
                for (uint hash = 0; hash < 16; hash++)
                {
                    Assert.False(GroundGrowthRules.IsAlive(GroundGrowthRules.KindAt(ground, (GrowthAnchors)a, (int)(hash & 1), hash, alive: false)));
                    Assert.False(GroundGrowthRules.IsAlive(GroundGrowthRules.KindAt(GrowthGround.Barren, (GrowthAnchors)a, 1, hash, alive: true)));
                }
            }
        }
    }

    [Fact]
    public void MediumCarriesAboutAThird()
    {
        double all = 0, few = 0;
        for (int level = 1; level <= GroundGrowthRules.MaxLevel; level++)
        {
            foreach (uint hash in BothSpreads)
            {
                int full = GroundGrowthRules.CountAt(level, thin: false, hash), thin = GroundGrowthRules.CountAt(level, thin: true, hash);
                Assert.InRange(thin, 1, Math.Max(1, (full + 1) / 2));
                Assert.InRange(full, 1, 6);
                all += full;
                few += thin;
            }
        }

        Assert.InRange(few / all, 0.25, 0.42);

        Assert.Equal(0, GroundGrowthRules.CountAt(0, thin: false, 0u));
    }

    [Fact]
    public void TheMeadow_HasCalmAndLushParts()
    {
        int calm = 0, lush = 0;
        for (int x = 0; x < Field; x++)
        {
            for (int z = 0; z < Field; z++)
            {
                float full = GroundGrowthRules.Meadow(x, z, Around);
                Assert.InRange(full, 0f, 1f);
                calm += full < 0.42f ? 1 : 0;
                lush += full > 0.7f ? 1 : 0;
            }
        }

        Assert.InRange(calm / (double)(Field * Field), 0.25, 0.65);
        Assert.InRange(lush / (double)(Field * Field), 0.2, 0.6);
    }

    /// <summary>The world is round. Where it closes, groups and meadow go on as anywhere else instead of breaking off in a straight
    /// line, and a lap further on it is the same ground.</summary>
    [Theory]
    [InlineData(1024)]
    [InlineData(1500)]
    [InlineData(WorldConstants.Circumference)]
    public void WhereTheWorldCloses_NothingBreaksOff(int circumference)
    {
        int period = WorldConstants.LatitudePeriodFor(circumference);
        double eastPatch = 0, eastMeadow = 0, northPatch = 0, northMeadow = 0, eastGroups = 0, northGroups = 0;
        const int Rows = 400;
        for (int i = 0; i < Rows; i++)
        {
            eastPatch += Math.Abs(GroundGrowthRules.Patch(circumference - 1, i, circumference) - GroundGrowthRules.Patch(0, i, circumference));
            eastMeadow += Math.Abs(GroundGrowthRules.Meadow(circumference - 1, i, circumference) - GroundGrowthRules.Meadow(0, i, circumference));
            northPatch += Math.Abs(GroundGrowthRules.Patch(i, period - 1, circumference) - GroundGrowthRules.Patch(i, 0, circumference));
            northMeadow += Math.Abs(GroundGrowthRules.Meadow(i, period - 1, circumference) - GroundGrowthRules.Meadow(i, 0, circumference));
            eastGroups += Math.Abs(GroundGrowthRules.Groups(circumference - 1, i, circumference) - GroundGrowthRules.Groups(0, i, circumference));
            northGroups += Math.Abs(GroundGrowthRules.Groups(i, period - 1, circumference) - GroundGrowthRules.Groups(i, 0, circumference));
            Assert.Equal(GroundGrowthRules.Groups(i, 7, circumference), GroundGrowthRules.Groups(i + circumference, 7 - period, circumference));
            Assert.Equal(GroundGrowthRules.Patch(i, 7, circumference), GroundGrowthRules.Patch(i - circumference, 7 + period, circumference));
            Assert.Equal(GroundGrowthRules.Meadow(i, 7, circumference), GroundGrowthRules.Meadow(i + circumference, 7 - period, circumference));
        }

        // Two unrelated columns differ by 0.18 (patches) and 0.52 (meadow) on average, two neighbours by 0.05.
        Assert.InRange(eastPatch / Rows, 0.0, 0.11);
        Assert.InRange(northPatch / Rows, 0.0, 0.11);
        Assert.InRange(eastGroups / Rows, 0.0, 0.60); // a block further on is half a group's radius
        Assert.InRange(northGroups / Rows, 0.0, 0.60);
        Assert.InRange(eastMeadow / Rows, 0.0, 0.20);
        Assert.InRange(northMeadow / Rows, 0.0, 0.20);
    }

    [Fact]
    public void EveryKind_HasAHeight()
    {
        var kinds = Enum.GetValues<GrowthKind>();
        Assert.Equal(GroundGrowthRules.Kinds, kinds.Length);
        Assert.All(kinds, kind => Assert.InRange(GroundGrowthRules.HeightOf(kind), 0.03f, GroundGrowthRules.MaxHeight));
    }
}
