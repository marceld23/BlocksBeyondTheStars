// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4806: the rules of the look (<see cref="StructureLook"/>), each on a small building. Every case also runs through the proofs every
/// refined building must pass and is planned in all four turns and mirrored.
/// </summary>
public sealed class StructureLookTests
{
    private static readonly GameContent Content = TestContent.Shared;

    private static readonly LookProfile Edges = new() { RoofEdges = true, ThinRims = true, HouseRuns = true };

    private static readonly LookProfile Everything = Edges with
    {
        FillSteps = true,
        FillDeepTreads = true,
        Awnings = true,
        Battlements = true,
        Sills = true,
        Bands = true,
        Canopies = true,
        MinCells = 30,
        Parts = new[] { new LookPart(BlockShape.HullVent, 10, 2), new LookPart(BlockShape.PipeRun, 5, 1), new LookPart(BlockShape.Antenna, 5, 1) },
    };

    private static ushort Id(string key) => Content.GetBlock(key)!.NumericId.Value;

    /// <summary>A small building under construction: a grid with a floor in row 0.</summary>
    private sealed class Site
    {
        public Site(int w, int h, int l, bool floor = true)
        {
            Grid = new VoxelGrid(w, h, l);
            Ground = floor ? LookGround.Row(0) : LookGround.Free;
            if (floor)
            {
                Box(0, 0, 0, w - 1, 0, l - 1, "stone");
            }
        }

        public VoxelGrid Grid { get; }

        public LookGround Ground { get; }

        public List<SettlementMarker> Markers { get; } = new();

        public LookView View => new(Grid, Markers, Ground);

        public Site Box(int x0, int y0, int z0, int x1, int y1, int z1, string key = "bricks", int shape = 0)
        {
            for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++)
                    for (int z = z0; z <= z1; z++)
                    {
                        Grid.Set(x, y, z, key == "air" ? (ushort)0 : Id(key), shape: shape);
                    }

            return this;
        }

        /// <summary>A hollow house: walls from row 1, a full deck as its top course in row <paramref name="deck"/>.</summary>
        public Site House(int x0, int z0, int x1, int z1, int deck, string key = "bricks")
            => Box(x0, 1, z0, x1, deck, z1, key).Box(x0 + 1, 1, z0 + 1, x1 - 1, deck - 1, z1 - 1, "air");

        public Site Mark(string type, int x, int y, int z, DoorWall wall = DoorWall.Unknown)
        {
            Markers.Add(new SettlementMarker(type, new Vector3i(x, y, z), wall));
            return this;
        }
    }

    /// <summary>Lays the look on a copy, runs every proof and every turn, and hands back the refined building.</summary>
    private static LookView Refined(Site site, LookProfile profile, LookMask? mask = null, long seed = 7, bool symmetric = true)
    {
        var g = site.Grid;
        var after = VoxelGrid.CopyOf(g.W, g.H, g.L, g.Blocks, g.Mods, g.Shapes);
        for (int i = 0; i < g.Blocks.Length; i++)
        {
            after.Keep[i] = g.Keep[i];
        }

        StructureLook.Apply(after, site.Markers, Content, profile, site.Ground, seed, mask);
        var view = new LookView(after, site.Markers, site.Ground);
        if (mask is null)
        {
            Assert.Empty(StructureLookProof.All(site.View, view, profile));
        }

        if (symmetric)
        {
            Assert.Empty(StructureLookProof.TurnsAndMirrors(site.View, profile, seed, mask));
        }

        return view;
    }

    private static BlockShape Form(LookView v, int x, int y, int z) => (BlockShape)ShapeCode.ShapeOf(v.Grid.ShapeAt(x, y, z));

    /// <summary>How many cells differ from the plain building, by form.</summary>
    private static Dictionary<BlockShape, int> Forms(Site site, LookView after)
        => StructureLookProof.Changed(site.View, after).GroupBy(i => (BlockShape)ShapeCode.ShapeOf(StructureLookProof.ShapeOf(after.Grid, i)))
            .ToDictionary(g => g.Key, g => g.Count());

    private static int Slope(int low) => HullEdgeForms.Slope(HullEdgeForms.Sides[0], HullEdgeForms.Sides[low]);

    private static void AssertForm(int descriptor, LookView v, int x, int y, int z)
        => Assert.True(StructureLookForms.Same(descriptor, v.Grid.ShapeAt(x, y, z)), $"({x}, {y}, {z}) is {Form(v, x, y, z)}");

    // ---------------------------------------------------------------- the gate

    [Fact]
    public void Gate_OpensAtItsGeneration_AndNewWorldsHaveIt()
    {
        Assert.Equal(64, WorldDescription.RefinedStructuresGeneration);
        Assert.True(StructureLook.For(WorldDescription.CurrentTerrainGeneration));
        Assert.False(StructureLook.For(63));
        Assert.True(StructureLook.For(64));
        Assert.Equal(5, SettlementPlan.RevisionFor(64));
        Assert.Equal(4, SettlementPlan.RevisionFor(63));
        Assert.True(new SettlementPlan(8, 8) { Revision = SettlementPlan.RefinedRevision }.IsRefined);
        Assert.False(new SettlementPlan(8, 8) { Revision = SettlementPlan.CosyRevision }.IsRefined);
    }

    [Fact]
    public void EmptyProfile_ChangesNothing()
    {
        Assert.True(new LookProfile().IsEmpty);
        var site = new Site(9, 8, 9).House(1, 1, 7, 7, 5);
        Assert.Empty(StructureLookProof.Same(site.View, Refined(site, new LookProfile())));
    }

    // ---------------------------------------------------------------- roof edges

    [Fact]
    public void FlatRoof_IsCutAllRound_WithCorners()
    {
        var site = new Site(9, 8, 9).House(1, 1, 7, 7, 5);
        var after = Refined(site, Edges);

        Assert.Equal(new Dictionary<BlockShape, int> { [BlockShape.Ramp] = 20, [BlockShape.CornerRamp] = 4 }, Forms(site, after));
        AssertForm(Slope(3), after, 1, 5, 4);
        AssertForm(Slope(4), after, 4, 5, 7);
        AssertForm(HullEdgeForms.OuterCorner(HullEdgeForms.Sides[0], HullEdgeForms.Sides[3], HullEdgeForms.Sides[5]), after, 1, 5, 1);
    }

    [Fact]
    public void RoofTurningInward_GetsTheInnerCorner()
    {
        var site = new Site(12, 8, 12).House(1, 1, 5, 10, 5).House(1, 1, 10, 5, 5);
        site.Box(2, 1, 2, 4, 4, 9, "air").Box(2, 1, 2, 9, 4, 4, "air");
        var after = Refined(site, Edges);

        AssertForm(HullEdgeForms.InnerCorner(HullEdgeForms.Sides[0], HullEdgeForms.Sides[2], HullEdgeForms.Sides[4]), after, 5, 5, 5);
        Assert.Equal(1, Forms(site, after)[BlockShape.InnerCornerRamp]);
        Assert.Equal(5, Forms(site, after)[BlockShape.CornerRamp]);
    }

    [Fact]
    public void ThinRim_FallsToTheStreet_AndTurnsInward()
    {
        var site = new Site(12, 9, 12).Box(1, 1, 1, 10, 5, 10).Box(6, 1, 6, 10, 5, 10, "air");
        site.Box(1, 6, 1, 10, 6, 10).Box(2, 6, 2, 9, 6, 9, "air").Box(6, 6, 6, 10, 6, 10, "air");
        site.Box(5, 6, 5, 5, 6, 10).Box(5, 6, 5, 10, 6, 5); // the rim follows the notch
        var after = Refined(site, Edges with { RoofEdges = true });

        AssertForm(Slope(5), after, 4, 6, 1);
        AssertForm(Slope(2), after, 5, 6, 8);
        AssertForm(HullEdgeForms.InnerCorner(HullEdgeForms.Sides[0], HullEdgeForms.Sides[2], HullEdgeForms.Sides[4]), after, 5, 6, 5);
        AssertForm(HullEdgeForms.OuterCorner(HullEdgeForms.Sides[0], HullEdgeForms.Sides[3], HullEdgeForms.Sides[5]), after, 1, 6, 1);
    }

    [Fact]
    public void GableOfSingleSteps_IsSmooth_AndItsEndsStayWalls()
    {
        var site = new Site(9, 10, 9).House(1, 1, 7, 7, 4).Box(2, 5, 1, 6, 5, 7).Box(3, 6, 1, 5, 6, 7).Box(4, 7, 1, 4, 7, 7);
        var after = Refined(site, Edges with { FillSteps = true });

        foreach (var (x, y) in new[] { (1, 4), (2, 5), (3, 6) })
        {
            AssertForm(Slope(3), after, x, y, 1); // up to the very end: a gable, no hip
            AssertForm(Slope(3), after, x, y, 4);
            AssertForm(Slope(2), after, 8 - x, y, 7);
        }

        Assert.Equal(BlockShape.Cube, Form(after, 4, 7, 4)); // the ridge drops alike on both sides
        Assert.DoesNotContain(BlockShape.CornerRamp, Forms(site, after).Keys);
    }

    [Fact]
    public void HipRoofOfDoubleSteps_IsFilledAllRound_AndItsStepsStayCubes()
    {
        var site = new Site(13, 10, 13).Box(1, 1, 1, 11, 5, 11).Box(3, 6, 3, 9, 6, 9);
        var after = Refined(site, Edges with { FillSteps = true });

        AssertForm(Slope(3), after, 1, 5, 6);  // the lowest edge is cut
        AssertForm(Slope(3), after, 2, 6, 6);  // the free cell before the step is filled
        Assert.Equal(BlockShape.Cube, Form(after, 3, 6, 6)); // and the step itself stays
        AssertForm(HullEdgeForms.OuterCorner(HullEdgeForms.Sides[0], HullEdgeForms.Sides[3], HullEdgeForms.Sides[5]), after, 2, 6, 2);
        Assert.Equal(32, StructureLookProof.Changed(site.View, after).Count(i => site.Grid.Blocks[i] == 0));
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 28)]
    public void DeepTread_IsFilledOnlyWhereTheProfileWantsIt(bool deep, int added)
    {
        var site = new Site(13, 10, 13).Box(1, 1, 1, 11, 5, 11).Box(4, 6, 4, 8, 6, 8);
        var after = Refined(site, Edges with { FillSteps = true, FillDeepTreads = deep });

        Assert.Equal(added > 0 ? 24 : 0, StructureLookProof.Changed(site.View, after).Count(i => site.Grid.Blocks[i] == 0));
        Assert.Equal(deep ? BlockShape.Cube : BlockShape.Ramp, Form(after, 4, 6, 6));
    }

    [Fact]
    public void FreeTopTwoByTwo_BecomesACap()
    {
        var site = new Site(8, 9, 8).Box(2, 1, 2, 5, 5, 5).Box(3, 6, 3, 4, 6, 4);
        var after = Refined(site, Edges);
        Assert.Equal(BlockShape.CornerRamp, Form(after, 3, 6, 3));
        Assert.Equal(8, Forms(site, after)[BlockShape.CornerRamp]); // the cap and the ring below it
    }

    [Fact]
    public void LongEdgesOnly_WhereTheProfileIsNoHouse()
    {
        var giant = new LookProfile { RoofEdges = true, UprightEdges = true, UnderSides = true, KeepRows = 0 };
        var steps = new Site(16, 6, 16, floor: false);
        for (int x = 1; x < 15; x++)
        {
            steps.Box(x, 1, x, x, 4, 14); // a diagonal: every edge one long
        }

        var after = Refined(steps, giant, symmetric: true);
        Assert.DoesNotContain(StructureLookProof.Changed(steps.View, after), i => StructureLookProof.CellOf(steps.Grid, i) is var p && p.X == p.Z && p.X is > 2 and < 13
            && Form(after, p.X, p.Y, p.Z) == BlockShape.CornerRamp);
    }

    [Fact]
    public void Block_InTheOpen_IsCutBelowAndUpright()
    {
        var profile = new LookProfile { RoofEdges = true, UprightEdges = true, UnderSides = true };
        var site = new Site(12, 12, 12, floor: false).Box(1, 1, 1, 10, 10, 10);
        var after = Refined(site, profile);

        Assert.Equal(new Dictionary<BlockShape, int> { [BlockShape.Ramp] = 12 * 8, [BlockShape.CornerRamp] = 8 }, Forms(site, after));
        AssertForm(HullEdgeForms.Slope(HullEdgeForms.Sides[1], HullEdgeForms.Sides[2]), after, 10, 1, 5);
        AssertForm(HullEdgeForms.Slope(HullEdgeForms.Sides[3], HullEdgeForms.Sides[5]), after, 1, 5, 1);
    }

    [Fact]
    public void GroundedBlock_IsNeverCutBelow()
    {
        var profile = new LookProfile { RoofEdges = true, UprightEdges = true, UnderSides = true, KeepRows = 0 };
        var site = new Site(12, 12, 12).Box(1, 0, 1, 10, 10, 10);
        site.Box(0, 0, 0, 11, 0, 11, "air").Box(1, 0, 1, 10, 0, 10); // no paving: the block stands in the bare earth
        var after = Refined(site, profile);
        Assert.All(StructureLookProof.Changed(site.View, after), i => Assert.True(StructureLookProof.CellOf(site.Grid, i).Y > 0));
    }

    // ---------------------------------------------------------------- walls

    [Fact]
    public void Awning_FallsAwayFromTheWall()
    {
        int slab = ShapeCode.Pack(BlockShape.Slab, 0);
        var site = new Site(9, 8, 9).House(1, 2, 7, 7, 5).Box(2, 3, 1, 5, 3, 1, "bricks", slab);
        var after = Refined(site, new LookProfile { Awnings = true });
        Assert.Equal(new Dictionary<BlockShape, int> { [BlockShape.LowRamp] = 4 }, Forms(site, after));
        AssertForm(ShapeCode.WithShape(Slope(5), (int)BlockShape.LowRamp), after, 3, 3, 1);
    }

    [Fact]
    public void CorniceOverPillars_IsCutOverItsWholeLength()
    {
        var site = new Site(15, 9, 9).Box(2, 1, 2, 12, 6, 6);
        site.Box(3, 1, 2, 6, 4, 2, "air").Box(8, 1, 2, 11, 4, 2, "air"); // deep between the pillars: covered, but no room
        Assert.Equal(new Dictionary<BlockShape, int> { [BlockShape.Ramp] = 24, [BlockShape.CornerRamp] = 4 }, Forms(site, Refined(site, Edges)));
    }

    /// <summary>The same deck over the same walls: a cut may lie over a hall that stands open, not over a room behind a door.</summary>
    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 16)]
    public void DeckOverARoom_StaysWhole(bool door, int cut)
    {
        var site = new Site(9, 9, 9).Box(1, 1, 1, 7, 5, 7).Box(2, 1, 2, 6, 5, 6, "air").Box(2, 6, 2, 6, 6, 6).Box(4, 1, 1, 5, 3, 1, "air");
        if (door)
        {
            site.Mark("door_slide", 4, 1, 1, DoorWall.AlongX);
        }

        Assert.Equal(cut, Forms(site, Refined(site, Edges)).Values.Sum());
    }

    [Fact]
    public void Merlons_KeepTheirCubes_AndGetSlabsBetween()
    {
        var site = new Site(11, 9, 11).Box(1, 1, 1, 9, 5, 9);
        for (int n = 1; n <= 9; n += 2)
        {
            site.Box(n, 6, 1, n, 6, 1).Box(n, 6, 9, n, 6, 9).Box(1, 6, n, 1, 6, n).Box(9, 6, n, 9, 6, n);
        }

        var after = Refined(site, Edges with { Battlements = true, FillSteps = true, FillDeepTreads = true });
        Assert.Equal(new Dictionary<BlockShape, int> { [BlockShape.Slab] = 16 }, Forms(site, after));
    }

    [Fact]
    public void UpperWindow_GetsASill_TheLowerOneNot()
    {
        var site = new Site(9, 13, 9).House(1, 4, 7, 7, 5).House(1, 4, 7, 7, 10);
        site.Box(2, 1, 5, 6, 4, 6, "air").Box(3, 2, 4, 5, 3, 4, "glass").Box(3, 7, 4, 5, 8, 4, "glass");
        var after = Refined(site, new LookProfile { Sills = true });
        Assert.Equal(new Dictionary<BlockShape, int> { [BlockShape.Panel] = 3 }, Forms(site, after));
        Assert.Equal(ShapeCode.Pack(BlockShape.Panel, 0, 1), after.Grid.ShapeAt(4, 6, 3)); // hangs at the top of its cell
    }

    [Fact]
    public void Sill_NeedsThreeFreeCellsBeforeTheWall()
    {
        var site = new Site(9, 13, 9).House(1, 4, 7, 7, 10).Box(3, 7, 4, 5, 8, 4, "glass").Box(1, 1, 1, 7, 9, 1);
        Assert.Empty(Forms(site, Refined(site, new LookProfile { Sills = true })));
    }

    [Fact]
    public void FencedRoof_GetsABandInstead()
    {
        int fence = ShapeCode.Pack(BlockShape.Fence, 0);
        var site = new Site(9, 8, 9).House(1, 1, 7, 7, 5).Box(1, 6, 1, 7, 6, 7, "bricks", fence).Box(2, 6, 2, 6, 6, 6, "air");
        var after = Refined(site, Edges with { Bands = true }, symmetric: false); // a turned fence has its own yaw
        Assert.Equal(new Dictionary<BlockShape, int> { [BlockShape.Panel] = 28 }, Forms(site, after));
        AssertForm(ShapeCode.Pack(BlockShape.Panel, 0, 3), after, 0, 5, 4); // against the wall
    }

    [Fact]
    public void TurretWithACutCap_LeavesTheFencedRoofItsBand()
    {
        int fence = ShapeCode.Pack(BlockShape.Fence, 0);
        var site = new Site(11, 11, 11).House(1, 1, 9, 9, 5).Box(1, 6, 1, 9, 6, 9, "bricks", fence).Box(2, 6, 2, 8, 6, 8, "air").Box(5, 6, 5, 6, 8, 6);
        var after = Refined(site, Edges with { Bands = true }, symmetric: false);
        Assert.Equal(new Dictionary<BlockShape, int> { [BlockShape.Panel] = 36, [BlockShape.CornerRamp] = 4 }, Forms(site, after));
    }

    /// <summary>The cut roof beside it, as high or higher, is another roof; and the band goes round no wall that rises past it.</summary>
    [Theory]
    [InlineData(5)]
    [InlineData(7)]
    public void CutRoofBesideAFencedOne_LeavesItItsBand(int deck)
    {
        int fence = ShapeCode.Pack(BlockShape.Fence, 0);
        var site = new Site(22, 10, 11).House(1, 1, 9, 9, 5).Box(1, 6, 1, 9, 6, 9, "bricks", fence).Box(2, 6, 2, 8, 6, 8, "air").House(13, 1, 19, 7, deck);
        var after = Refined(site, Edges with { Bands = true }, symmetric: false);
        Assert.Equal(new Dictionary<BlockShape, int> { [BlockShape.Panel] = 36, [BlockShape.Ramp] = 20, [BlockShape.CornerRamp] = 4 }, Forms(site, after));
    }

    [Fact]
    public void StreetDoor_GetsACanopyWiderThanItself_InItsMiddle()
    {
        var site = new Site(11, 9, 11).House(1, 3, 9, 9, 6).Box(4, 1, 3, 5, 3, 3, "air").Mark("door_slide", 4, 1, 3, DoorWall.AlongX);
        var after = Refined(site, new LookProfile { Canopies = true });
        Assert.Equal(new Dictionary<BlockShape, int> { [BlockShape.LowRamp] = 4 }, Forms(site, after));
        AssertForm(ShapeCode.WithShape(Slope(5), (int)BlockShape.LowRamp), after, 3, 4, 2);
    }

    [Fact]
    public void Struts_BecomePostsAndBeams()
    {
        var site = new Site(12, 14, 12).Box(2, 1, 2, 2, 10, 2, "steel_wall").Box(9, 1, 2, 9, 10, 2, "steel_wall").Box(2, 11, 2, 9, 11, 2, "steel_wall");
        var after = Refined(site, new LookProfile { StrutsAsBeams = true, KeepRows = 0 });
        Assert.Equal(new Dictionary<BlockShape, int> { [BlockShape.Post] = 20, [BlockShape.Beam] = 6 }, Forms(site, after)); // the two corners stay cubes
        site.Box(1, 11, 1, 3, 12, 3, "steel_wall").Box(8, 11, 1, 10, 12, 3, "steel_wall");
        after = Refined(site, new LookProfile { StrutsAsBeams = true, KeepRows = 0 });
        Assert.Equal(new Dictionary<BlockShape, int> { [BlockShape.Post] = 20, [BlockShape.Beam] = 4 }, Forms(site, after));
    }

    [Fact]
    public void FreeColumn_GetsAPoint()
    {
        var site = new Site(9, 6, 5);
        for (int x = 1; x < 8; x += 2)
        {
            site.Box(x, 1, 2, x, 2, 2, "wood_planks");
        }

        Assert.Empty(Forms(site, Refined(site, new LookProfile { Tips = BlockShape.Cone }))); // two high: only where the profile allows it
        Assert.Equal(4, Forms(site, Refined(site, new LookProfile { Tips = BlockShape.Cone, TipRows = 1 }))[BlockShape.Cone]);
    }

    [Fact]
    public void Coping_LiesOnTheWholeRim_AndTheRimStaysPlain()
    {
        var site = new Site(9, 9, 9).Box(1, 1, 1, 7, 5, 7).Box(1, 6, 1, 7, 6, 7).Box(2, 6, 2, 6, 6, 6, "air");
        var after = Refined(site, Edges with { PlainRimShare = 1 });
        Assert.Equal(new Dictionary<BlockShape, int> { [BlockShape.Slab] = 24 }, Forms(site, after));
        var low = new Site(9, 7, 9).Box(1, 1, 1, 7, 5, 7).Box(1, 6, 1, 7, 6, 7).Box(2, 6, 2, 6, 6, 6, "air"); // no row above the rim
        Assert.Equal(20, Forms(low, Refined(low, Edges with { PlainRimShare = 1 }))[BlockShape.Ramp]);
    }

    [Fact]
    public void Base_IsOnlyADye_AndOnlyOnPlating()
    {
        var site = new Site(9, 8, 9).House(1, 1, 7, 7, 5, "iron_wall").Box(1, 1, 1, 1, 1, 7, "bricks");
        var after = Refined(site, new LookProfile { BaseDye = 0x303238 }, symmetric: false);
        Assert.Empty(Forms(site, after));
        Assert.Equal((0x303238, 0), after.Grid.Mods[site.Grid.Index(4, 1, 1)]);
        Assert.Equal(17, after.Grid.Mods.Count);
    }

    // ---------------------------------------------------------------- what stays

    [Fact]
    public void ThreeLowestRows_Stay()
    {
        for (int deck = 1; deck <= 5; deck++)
        {
            var site = new Site(9, 8, 9).Box(1, 1, 1, 7, deck, 7);
            Assert.Equal(deck > 3 ? 24 : 0, StructureLookProof.Changed(site.View, Refined(site, Edges)).Count);
        }
    }

    [Fact]
    public void RingRoundAMarker_Stays()
    {
        var site = new Site(13, 8, 9).House(1, 1, 11, 7, 5).Mark("sign", 6, 5, 0);
        var after = Refined(site, Edges);
        Assert.All(Enumerable.Range(4, 5), x => Assert.Equal(BlockShape.Cube, Form(after, x, 5, 1)));
        Assert.Equal(BlockShape.Ramp, Form(after, 3, 5, 1));
        Assert.Equal(BlockShape.Ramp, Form(after, 9, 5, 1));
    }

    [Theory]
    [InlineData("ladder")]
    [InlineData("torch")]
    [InlineData("table_lamp")]
    [InlineData("glass")]
    [InlineData("rune_stone")]
    public void BlockThatHoldsSomething_Stays(string key)
    {
        var site = new Site(13, 8, 9).House(1, 1, 11, 7, 5).Box(6, 5, 0, 6, 5, 0, key);
        var after = Refined(site, Edges, symmetric: false); // a lamp is not turned with the building here
        Assert.Equal(BlockShape.Cube, Form(after, 6, 5, 1));
        Assert.Equal(BlockShape.Ramp, Form(after, 5, 5, 1));
    }

    [Fact]
    public void LampSunkIntoTheRoof_IsAWallLikeAnyOther()
    {
        var site = new Site(9, 8, 9).House(1, 1, 7, 7, 5).Box(2, 5, 4, 2, 5, 4, "light_white").Box(4, 5, 2, 4, 5, 2, "strip_light_warm");
        Assert.Equal(24, StructureLookProof.Changed(site.View, Refined(site, Edges)).Count);
    }

    [Theory]
    [InlineData("glass")]
    [InlineData("sand")]
    [InlineData("glyph_stone")]
    [InlineData("crate")]
    [InlineData("wood_log")]
    [InlineData("crystal")]
    public void MaterialThatTakesNoForm_Stays(string key)
    {
        var site = new Site(9, 8, 9).Box(1, 1, 1, 7, 5, 7, key);
        Assert.Empty(Forms(site, Refined(site, Edges)));
    }

    [Fact]
    public void ProfileNamesMoreAndFewerMaterials()
    {
        var alien = new Site(9, 8, 9).Box(1, 1, 1, 7, 5, 7, "crystal");
        Assert.Equal(24, StructureLookProof.Changed(alien.View, Refined(alien, Edges with { ExtraBlocks = new[] { "crystal" } })).Count);
        var bricks = new Site(9, 8, 9).Box(1, 1, 1, 7, 5, 7);
        Assert.Empty(Forms(bricks, Refined(bricks, Edges with { NeverBlocks = new[] { "bricks" } })));
    }

    [Fact]
    public void NamedBlock_ClosesASideLikeAWall_AndSoDoesAnOre()
    {
        var carved = new Site(9, 8, 9).Box(1, 1, 1, 7, 5, 7, "carved_obsidian");
        Assert.Empty(Forms(carved, Refined(carved, Edges)));
        Assert.Equal(24, Forms(carved, Refined(carved, Edges with { ExtraBlocks = new[] { "carved_obsidian" } })).Values.Sum());
        var onOre = new Site(9, 8, 9).Box(1, 1, 1, 7, 4, 7, "carbon").Box(1, 5, 1, 7, 5, 7);
        Assert.Equal(24, Forms(onOre, Refined(onOre, Edges)).Values.Sum());
    }

    [Fact]
    public void RoundPlatform_HasNoSlopeAlone()
    {
        var site = new Site(17, 16, 17).Box(7, 1, 7, 9, 9, 9);
        for (int x = 1; x <= 15; x++)
            for (int z = 1; z <= 15; z++)
            {
                int d = ((x - 8) * (x - 8)) + ((z - 8) * (z - 8));
                site.Box(x, 10, z, x, d is > 31 and <= 37 ? 11 : 10, z, d <= 37 ? "bricks" : "air");
            }

        Assert.NotEmpty(Forms(site, Refined(site, Edges with { UnderSides = true, UprightEdges = true })));
    }

    [Fact]
    public void EaveOfLogs_TakesTheRoofAboveIt()
    {
        var site = new Site(9, 9, 9).Box(1, 1, 1, 7, 4, 7, "wood_log").Box(2, 5, 1, 6, 5, 7, "wood_planks").Box(3, 6, 1, 5, 6, 7, "wood_planks");
        var after = Refined(site, Edges);
        AssertForm(Slope(3), after, 1, 4, 4);
        Assert.Equal(Id("wood_planks"), after.Grid.Get(1, 4, 4));
    }

    [Fact]
    public void KeptCellsAndHandMadeForms_Stay()
    {
        int stairs = ShapeCode.Pack(BlockShape.Stairs, 0);
        var site = new Site(13, 8, 9).House(1, 1, 11, 7, 5);
        site.Grid.Keep[site.Grid.Index(1, 5, 4)] = true;
        site.Box(11, 5, 4, 11, 5, 4, "bricks", stairs);
        var after = Refined(site, Edges);
        Assert.Equal(BlockShape.Cube, Form(after, 1, 5, 4));
        Assert.Equal(BlockShape.Ramp, Form(after, 1, 5, 3)); // with the corner, three cells are left beside it
        Assert.Equal(stairs, after.Grid.ShapeAt(11, 5, 4));
    }

    [Fact]
    public void HouseWallToWall_StaysClosedBetween()
    {
        var site = new Site(17, 8, 9).House(1, 1, 7, 7, 5).House(8, 1, 14, 7, 5, "concrete");
        var regions = new[] { new LookRegion(1, 0, 1, 7, 7, 7, Edges, 1), new LookRegion(8, 0, 1, 14, 7, 7, Edges, 2) };
        var after = site.View with { Grid = site.View.Grid };
        var grid = VoxelGrid.CopyOf(17, 8, 9, site.Grid.Blocks);
        StructureLook.Plan(site.Grid, site.Markers, Content, regions, site.Ground).Lay(grid);
        after = after with { Grid = grid };
        Assert.Empty(StructureLookProof.All(site.View, after, Edges));
        Assert.Equal(BlockShape.Cube, Form(after, 7, 5, 4));
        Assert.Equal(BlockShape.Cube, Form(after, 8, 5, 4));
        Assert.Equal(BlockShape.Ramp, Form(after, 7, 5, 1));
    }

    [Fact]
    public void HollowUnderARoof_CountsAsFull_OnlyWhenTheProfileSaysSo()
    {
        // Rings over an empty attic, as the code-built houses have them.
        var site = new Site(8, 9, 8).House(1, 1, 6, 6, 4).Box(2, 5, 2, 5, 5, 5).Box(3, 5, 3, 4, 5, 4, "air").Box(3, 6, 3, 4, 6, 4);
        Assert.Equal(BlockShape.Cube, Form(Refined(site, Edges), 2, 5, 3));
        var after = Refined(site, Edges with { HollowRoofs = true });
        AssertForm(Slope(3), after, 2, 5, 3);
        site.Mark("loot", 3, 5, 3); // somebody can get in there: it is a room
        Assert.Equal(BlockShape.Cube, Form(Refined(site, Edges with { HollowRoofs = true, MarkerRing = 0 }), 2, 5, 3));
    }

    // ---------------------------------------------------------------- parts and limits

    [Fact]
    public void Parts_StandInOneGroup_OnTheRoof()
    {
        var site = new Site(15, 9, 11).House(1, 1, 13, 9, 5);
        var parts = new LookProfile
        {
            Parts = new[] { new LookPart(BlockShape.HullVent, 10, 2), new LookPart(BlockShape.PipeRun, 5, 1), new LookPart(BlockShape.Antenna, 5, 1) },
        };
        for (long seed = 0; seed < 20; seed++)
        {
            var after = Refined(site, parts, seed: seed);
            var forms = Forms(site, after);
            Assert.Equal((2, 1), (forms[BlockShape.HullVent], forms[BlockShape.Antenna]));
            Assert.InRange(forms[BlockShape.PipeRun], 1, 3);
            var cells = StructureLookProof.Changed(site.View, after).ConvertAll(i => StructureLookProof.CellOf(site.Grid, i));
            Assert.All(cells, c => Assert.Equal(6, c.Y));
            Assert.InRange(cells.Max(c => c.X) - cells.Min(c => c.X), 0, 8);
        }
    }

    [Fact]
    public void SpreadParts_AreTheSameOnBothHalves()
    {
        var site = new Site(42, 12, 20, floor: false).Box(1, 1, 1, 40, 10, 18, "iron_wall");
        var after = Refined(site, new LookProfile { PartsInGroup = false, Parts = new[] { new LookPart(BlockShape.HullVent, 5, 24, Walls: true) } });
        var cells = StructureLookProof.Changed(site.View, after).ConvertAll(i => StructureLookProof.CellOf(site.Grid, i));
        Assert.InRange(cells.Count, 24, 27);
        Assert.All(cells, c => Assert.Contains(new Vector3i(41 - c.X, c.Y, c.Z), cells));
        Assert.All(cells, c => Assert.NotEqual(0, c.Y)); // nothing hangs from the belly
    }

    [Fact]
    public void Limit_DropsPartsFirst_AndNeverRoofEdges()
    {
        var site = new Site(15, 9, 11).House(1, 1, 13, 9, 5);
        var all = Forms(site, Refined(site, Everything));
        Assert.True(all.ContainsKey(BlockShape.HullVent));
        var less = Forms(site, Refined(site, Everything with { MaxAdded = 0 }));
        Assert.Equal((36, 4), (less[BlockShape.Ramp], less[BlockShape.CornerRamp]));
        Assert.False(less.ContainsKey(BlockShape.HullVent));
    }

    [Fact]
    public void FullChunk_LosesWholeGroups()
    {
        var site = new Site(16, 9, 16).House(1, 1, 14, 14, 5);
        var forms = Forms(site, Refined(site, Everything with { MaxPerChunk = 52 }));
        Assert.Equal(52, forms.Values.Sum());
    }

    // ---------------------------------------------------------------- ruins

    [Fact]
    public void Ruin_WearsWhatStillStands_AndBreaksAtItsEdges()
    {
        var profile = Edges with { RuinEdges = 1, Rubble = 1, Parts = new[] { new LookPart(BlockShape.HullVent, 100, 2) } };
        var site = new Site(13, 9, 9).House(1, 1, 11, 7, 5);
        var plan = StructureLook.Plan(site.Grid, site.Markers, Content, profile, site.Ground, 3);
        site.Box(6, 3, 1, 11, 5, 7, "air");        // half of it fell …
        site.Box(12, 1, 4, 12, 1, 5).Mark("loot", 12, 2, 5); // … and lies beside, with something on it
        var grid = VoxelGrid.CopyOf(13, 9, 9, site.Grid.Blocks);
        plan.LayRuin(grid, site.Markers, site.Ground);
        var after = site.View with { Grid = grid };

        Assert.Empty(StructureLookProof.OnlyTheLookDiffers(site.View, after));
        Assert.Equal(BlockShape.Ramp, Form(after, 2, 5, 1));                       // the look where it stands
        Assert.NotEqual(BlockShape.Cube, Form(after, 5, 5, 1));                    // the end of a wall that broke off
        Assert.Equal(BlockShape.Cube, Form(after, 8, 2, 1));                       // its flat rest stays a wall
        Assert.NotEqual(BlockShape.Cube, Form(after, 12, 1, 4));                   // rubble
        Assert.Equal(BlockShape.Cube, Form(after, 12, 1, 5));                      // but not under a find
        Assert.DoesNotContain(BlockShape.HullVent, Forms(site, after).Keys);
        Assert.DoesNotContain(StructureLookProof.Changed(site.View, after), i => site.Grid.Blocks[i] == 0);
    }

    [Fact]
    public void Labyrinth_KeepsItsLowWalls()
    {
        var site = new Site(13, 19, 5).Box(1, 1, 2, 11, 16, 2); // so high that no jump from the low rest gets near its broken top
        var plan = StructureLook.Plan(site.Grid, site.Markers, Content, new LookProfile { RuinEdges = 1, RuinKeepRows = 3 }, site.Ground, 3);
        site.Box(1, 3, 2, 4, 16, 2, "air").Box(5, 16, 2, 8, 16, 2, "air");
        var grid = VoxelGrid.CopyOf(13, 19, 5, site.Grid.Blocks);
        plan.LayRuin(grid, site.Markers, site.Ground);
        var changed = StructureLookProof.Changed(site.View, site.View with { Grid = grid }).ConvertAll(i => StructureLookProof.CellOf(grid, i));
        Assert.NotEmpty(changed);
        Assert.All(changed, c => Assert.True(c.Y > 3));
    }

    // ---------------------------------------------------------------- hand lists

    [Fact]
    public void HandList_TurnsWithTheBuilding_AlsoWhatHangs()
    {
        var trim = new StructureTrim { Joints = { "+x" }, Masks = { new List<int> { 1, 5, 1, 7, 5, 2 } } };
        foreach (int low in new[] { 2, 3, 4, 5 })
        {
            int d = HullEdgeForms.Slope(HullEdgeForms.Sides[1], HullEdgeForms.Sides[low]);
            trim.Cells.Add(new StructureTrimCell
            {
                X = low,
                Y = 8,
                Z = 3,
                Expect = "bricks",
                Form = ShapeCode.ShapeOf(d),
                Yaw = ShapeCode.OrientationOf(d),
                Up = ShapeCode.UpFaceOf(d),
            });
        }

        for (int turns = 0; turns < 8; turns++)
        {
            bool mirrored = turns >= 4;
            var mask = LookMask.From(trim, 9, 11, turns % 4, Content, mirrored);
            for (int n = 0; n < 4; n++)
            {
                int low = LookMask.TurnSide(2 + n, turns % 4, mirrored);
                Assert.True(StructureLookForms.Same(HullEdgeForms.Slope(HullEdgeForms.Sides[1], HullEdgeForms.Sides[low]), mask.Cells[n].Shape));
            }

            Assert.Equal(1 << LookMask.TurnSide(2, turns % 4, mirrored), mask.Joints);
        }

        Assert.True(LookMask.From(trim, 9, 11, 1, Content).Covers(8, 5, 1)); // (1, 5, 2) turned once: (11 - 1 - 2, 1)
    }

    [Fact]
    public void HandList_SetsItsCells_SkipsWhatChanged_AndClosesJoints()
    {
        var site = new Site(9, 8, 9).House(1, 1, 7, 7, 5);
        var trim = new StructureTrim { Masks = { new List<int> { 1, 5, 1, 7, 5, 1 } } };
        trim.Cells.Add(new StructureTrimCell { X = 4, Y = 5, Z = 4, Expect = "bricks", Form = (int)BlockShape.Dome, Block = "concrete", Tint = 0x112233 });
        trim.Cells.Add(new StructureTrimCell { X = 3, Y = 5, Z = 4, Expect = "stone", Form = (int)BlockShape.Dome });
        trim.Cells.Add(new StructureTrimCell { X = 4, Y = 6, Z = 5, Expect = "air", Form = (int)BlockShape.Slab, Block = "bricks" });
        var after = Refined(site, Edges, LookMask.From(trim, 9, 9, 0, Content), symmetric: false);

        Assert.Equal((BlockShape.Dome, Id("concrete")), (Form(after, 4, 5, 4), after.Grid.Get(4, 5, 4)));
        Assert.Equal(BlockShape.Cube, Form(after, 3, 5, 4));
        Assert.Equal(BlockShape.Slab, Form(after, 4, 6, 5));
        Assert.Equal(BlockShape.Cube, Form(after, 4, 5, 1)); // under the mask
        Assert.Equal(BlockShape.Ramp, Form(after, 4, 5, 7));

        trim.Off = true;
        Assert.Equal(2, StructureLookProof.Changed(site.View, Refined(site, Edges, LookMask.From(trim, 9, 9, 0, Content), symmetric: false)).Count);
    }

    /// <summary>In a ruin a list's part falls with a block it touched, and one that leaned on it falls too; what lies on the ground or
    /// still has its wall stays, and so does a cut whose own block stands. A building that never falls gets its list as it is.</summary>
    [Fact]
    public void HandList_InARuin_KeepsOnlyWhatIsCarried()
    {
        var site = new Site(11, 9, 5).Box(2, 1, 2, 2, 6, 2).Box(8, 1, 2, 8, 6, 2);
        int slab = ShapeCode.Pack(BlockShape.Slab, 0);
        var mask = new LookMask();
        foreach (var (x, y) in new[] { (3, 5), (4, 5), (7, 5), (6, 5), (5, 1), (5, 8) }) // a pair on each wall, one on the floor, one in the air
        {
            mask.Cells.Add(new LookMask.HandCell(x, y, 2, 0, slab, Id("bricks"), null));
        }

        mask.Cells.Add(new LookMask.HandCell(2, 3, 2, null, Slope(3), null, null));
        VoxelGrid Copy() => VoxelGrid.CopyOf(site.Grid.W, site.Grid.H, site.Grid.L, site.Grid.Blocks, site.Grid.Mods, site.Grid.Shapes);
        var plan = StructureLook.Plan(Copy(), site.Markers, Content, new LookProfile(), site.Ground, 1, mask)!;

        var whole = Copy();
        Assert.Equal(7, plan.Lay(whole));

        var ruin = Copy();
        for (int y = 4; y <= 6; y++)
        {
            ruin.Clear(2, y, 2);
        }

        Assert.Equal(4, plan.LayRuin(ruin, site.Markers, site.Ground));
        Assert.Equal(new[] { false, false, true, true, true, false },
            new[] { ruin.Solid(3, 5, 2), ruin.Solid(4, 5, 2), ruin.Solid(7, 5, 2), ruin.Solid(6, 5, 2), ruin.Solid(5, 1, 2), ruin.Solid(5, 8, 2) });
        Assert.Equal(Slope(3), ruin.ShapeAt(2, 3, 2));
    }

    /// <summary>The proof itself: a stone may lie on bare ground, not over a shaft with a floor below.</summary>
    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public void NothingHangs_KnowsBareGroundFromAShaft(bool shaft, int findings)
    {
        var before = new VoxelGrid(5, 6, 5);
        if (shaft)
        {
            before.Set(2, 0, 2, Id("stone"));
        }

        var after = VoxelGrid.CopyOf(5, 6, 5, before.Blocks, before.Mods, before.Shapes);
        after.Set(2, 3, 2, Id("stone"), shape: ShapeCode.Pack(BlockShape.Slab, 0));
        var none = new List<SettlementMarker>();
        Assert.Equal(findings, StructureLookProof.NothingHangs(new LookView(before, none, LookGround.Row(2)), new LookView(after, none, LookGround.Row(2))).Count);
    }

    [Fact]
    public void Joint_IsClosed()
    {
        var site = new Site(7, 7, 9).Box(0, 1, 1, 6, 5, 7);
        var trim = new StructureTrim { Joints = { "+x" } };
        var after = Refined(site, Edges, LookMask.From(trim, 7, 9, 0, Content), symmetric: false);
        Assert.Equal(BlockShape.Cube, Form(after, 6, 5, 4));
        AssertForm(Slope(5), after, 6, 5, 1);
        AssertForm(Slope(3), after, 0, 5, 4);
    }

    // ---------------------------------------------------------------- the sink

    private sealed class World : IStructureCellSink
    {
        public Dictionary<Vector3i, (ushort Block, int Shape)> Cells { get; } = new();

        public void Set(int x, int y, int z, Shared.Primitives.BlockId block, int tint, int glow, int shape) => Cells[new Vector3i(x, y, z)] = (block.Value, shape);

        public Shared.Primitives.BlockId Get(int x, int y, int z) => new(Cells.TryGetValue(new Vector3i(x, y, z), out var c) ? c.Block : (ushort)0);

        public void Mark(string type, int x, int y, int z, string data)
        {
        }
    }

    [Fact]
    public void Sink_PassesEveryWriteOn_AndClosesForeignRock()
    {
        var world = new World();
        for (int y = -8; y <= 5; y++)
            for (int z = -1; z <= 9; z++)
            {
                world.Cells[new Vector3i(108, y, z)] = (Id("stone"), 0); // a cliff right behind the building
            }

        var sink = new StructureLookSink(world);
        for (int x = 100; x < 108; x++)
            for (int y = 0; y <= 5; y++)
                for (int z = 0; z < 8; z++)
                {
                    sink.Set(x, y, z, new(Id("bricks")), 0, 0, 0);
                }

        Assert.Equal(8 * 6 * 8, world.Cells.Values.Count(c => c.Block == Id("bricks") && c.Shape == 0));
        int changed = sink.Finish(Edges, Content, 5, floorRow: -1);

        Assert.Equal(22, changed);
        Assert.Equal(0, world.Cells[new Vector3i(107, 5, 4)].Shape);
        Assert.True(StructureLookForms.Same(Slope(3), world.Cells[new Vector3i(100, 5, 4)].Shape));
        Assert.All(world.Cells.Where(c => c.Key.X == 108), c => Assert.Equal((Id("stone"), 0), c.Value));
        Assert.Equal(0, new StructureLookSink(world).Finish("story", Content, 5));
    }
}
