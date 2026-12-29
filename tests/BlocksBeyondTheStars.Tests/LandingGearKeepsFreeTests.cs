// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>Nothing that puts blocks into the world by itself shuts a parked ship in (#4796): trees, plants, water, falling sand, snow,
/// fire and building sites leave the legs, the ramp and the room over it free. And the search for another place for a parked ship ends
/// after so much ground (#4795).</summary>
public sealed class LandingGearKeepsFreeTests : IDisposable
{
    private readonly LandingBench _w = new();
    private readonly PlayerSession _ada;
    private readonly int _x;
    private readonly int _z;
    private readonly int _top;
    private readonly Vector3i _origin;
    private readonly LandingGear _gear;

    public LandingGearKeepsFreeTests()
    {
        _ada = _w.Server.AddLocalPlayer("Ada");
        (_x, _z) = _w.Place;
        _top = _w.Field(_x, _z, 16);
        _w.Land(_ada, _x, _z, _top);
        _origin = _w.Server.ShipOriginOf("Ada");
        _gear = _w.Server.LandingGearForTest("Ada")!;
        Assert.False(_gear.IsLadder);
        Assert.Equal(4, _gear.Legs.Count);
    }

    public void Dispose() => _w.Dispose();

    /// <summary>The foot of the ramp: a cell right on the field.</summary>
    private Vector3i Foot
    {
        get
        {
            var step = _gear.Ramp.OrderBy(c => c.Z).ThenByDescending(c => c.X).First();
            var foot = new Vector3i(_origin.X + step.X, _origin.Y + step.Y, _origin.Z + step.Z);
            Assert.Equal(_top + 1, foot.Y);
            return foot;
        }
    }

    private List<Vector3i> KeptFree()
    {
        var cells = _gear.Legs.Select(l => new Vector3i(_origin.X + l.X, _origin.Y + l.TopY, _origin.Z + l.Z)).ToList();
        foreach (var c in _gear.Ramp)
        {
            cells.AddRange(Enumerable.Range(0, 3).Select(up => new Vector3i(_origin.X + c.X, _origin.Y + c.Y + up, _origin.Z + c.Z)));
        }

        return cells;
    }

    private void AssertFree() => Assert.All(KeptFree(), c => Assert.Equal((c, 0), (c, _w.At(c.X, c.Y, c.Z))));

    private ushort At(Vector3i c) => _w.At(c.X, c.Y, c.Z);

    private void Soil(Vector3i above)
    {
        for (int dx = -2; dx <= 2; dx++)
        {
            for (int dz = -2; dz <= 2; dz++)
            {
                _w.Set(above.X + dx, _top, above.Z + dz, "dirt");
            }
        }
    }

    private void ShipLeaves() => _w.Hover(_ada, _x, _z, _top + 40);

    [Theory]
    [InlineData("flora_sapling", "wood_log")]
    [InlineData("flora_sapling_conifer", "wood_log")]
    [InlineData("flora_sapling_bush", "tree_leaves")]
    [InlineData("flora_sapling_mahogany", "giant_log")]
    public void ATreeBesideTheRamp_Grows_AndLeavesTheWayOutFree(string sapling, string trunk)
    {
        var at = new Vector3i(Foot.X + 1, Foot.Y, Foot.Z);
        Soil(at);
        _w.Set(at.X, at.Y, at.Z, sapling);

        Assert.True(_w.Server.TryGrowTreeForTest(at.X, at.Y, at.Z));

        Assert.Equal(LandingBench.Block(trunk).Value, At(at));
        AssertFree();
    }

    [Fact]
    public void ABushBesideTheRamp_HasLeavesOnTheOtherSideOnly()
    {
        var at = new Vector3i(Foot.X + 1, Foot.Y, Foot.Z);
        Soil(at);
        _w.Set(at.X, at.Y, at.Z, "flora_sapling_bush");
        Assert.True(_w.Server.TryGrowTreeForTest(at.X, at.Y, at.Z));

        Assert.Equal(LandingBench.Block("tree_leaves").Value, _w.At(at.X + 1, at.Y, at.Z));
        Assert.Equal(0, At(Foot));
    }

    [Fact]
    public void ASaplingUnderTheRamp_WaitsUntilTheShipIsGone()
    {
        var foot = Foot;
        Soil(foot);
        _w.Set(foot.X, foot.Y, foot.Z, "flora_sapling");

        Assert.False(_w.Server.TryGrowTreeForTest(foot.X, foot.Y, foot.Z));
        Assert.Equal(LandingBench.Block("flora_sapling").Value, At(foot));

        ShipLeaves();
        Assert.True(_w.Server.TryGrowTreeForTest(foot.X, foot.Y, foot.Z));
        Assert.Equal(LandingBench.Block("wood_log").Value, At(foot));
    }

    [Fact]
    public void APickedPlantUnderTheRamp_ComesBackOnceTheShipIsGone()
    {
        var foot = Foot;
        Soil(foot);
        _w.Set(foot.X, foot.Y, foot.Z, "flora_plant");
        _ada.State.AboardShip = false;
        _ada.State.Position = new Vector3f(foot.X + 0.5f, foot.Y, foot.Z - 2.5f);
        _w.Server.MineBlock("Ada", foot.X, foot.Y, foot.Z);
        Assert.Equal(0, At(foot));

        _w.Tick(3, 31);
        AssertFree();

        ShipLeaves();
        _w.Tick(8, 31); // in a dry season it takes longer
        Assert.Equal(LandingBench.Block("flora_plant").Value, At(foot));
    }

    [Theory]
    [InlineData("water")]
    [InlineData("lava")]
    public void AFluid_FlowsAroundTheGear(string fluid)
    {
        var foot = Foot;
        _w.Server.PlaceFluidSource(fluid, foot.X, foot.Y, foot.Z - 1);
        _w.Tick(200, 0.25);

        Assert.NotEqual(0, _w.At(foot.X, foot.Y, foot.Z - 2));
        AssertFree();
    }

    [Fact]
    public void FallingSand_StopsOverTheRamp_AndFallsOnOnceTheShipIsGone()
    {
        var foot = Foot;
        var sand = LandingBench.Block("sand").Value;
        _w.Set(foot.X, foot.Y + 6, foot.Z, "sand");
        _w.Server.WakeGranularForTest(foot.X, foot.Y + 6, foot.Z);
        _w.Tick(20);
        AssertFree();
        Assert.Contains(Enumerable.Range(3, 4), up => _w.At(foot.X, foot.Y + up, foot.Z) == sand);

        ShipLeaves();
        _w.Tick(20);
        Assert.Equal(sand, At(foot));
    }

    [Fact]
    public void Snow_DoesNotSettleOnTheRamp()
    {
        var foot = Foot;
        Assert.False(_w.Server.SnowSurfaceForTest(foot.X, foot.Y + 1, foot.Z, out _));
        Assert.True(_w.Server.SnowSurfaceForTest(foot.X, foot.Y + 1, foot.Z - 3, out _));

        ShipLeaves();
        Assert.True(_w.Server.SnowSurfaceForTest(foot.X, foot.Y + 1, foot.Z, out _));
    }

    [Fact]
    public void WhatBurnsUnderTheRamp_LeavesNoAsh()
    {
        var foot = Foot;
        var beside = new Vector3i(foot.X + 3, foot.Y, foot.Z);
        foreach (var c in new[] { foot, beside })
        {
            Soil(c);
            _w.Set(c.X, c.Y, c.Z, "flora_bush");
            _w.Server.IgniteForTest(c.X, c.Y, c.Z);
        }

        _w.Tick(30, 0.25);

        Assert.Equal(LandingBench.Block("ash").Value, At(beside));
        Assert.NotEqual(LandingBench.Block("ash").Value, At(foot));
        Assert.NotEqual(LandingBench.Block("fire").Value, At(foot));
    }

    [Fact]
    public void ABuildingSiteBesideTheRamp_DoesNotGrowIntoIt()
    {
        var foot = Foot;
        var ben = _w.Server.AddLocalPlayer("Ben");
        ben.State.InstantBuild = true;
        ben.State.AboardShip = false;
        var keel = new Vector3i(foot.X + 3, foot.Y, foot.Z);
        ben.State.Position = new Vector3f(keel.X + 0.5f, keel.Y + 1f, keel.Z - 1.5f);
        _w.Server.PlaceShipCoreForTest("Ben", keel.X, keel.Y, keel.Z);
        for (int i = 0; i < 3; i++)
        {
            // The box of the site grows to the west and its corner with it: always the cell beside the westernmost one.
            _w.Server.HandleStructureEditForTest("Ben", new StructureEditIntent { StructureId = "shipyard:Ben", X = -1, Y = 0, Z = 0, ItemKey = "iron_wall" });
        }

        Assert.Equal(3, _w.Server.ConstructionBoundsForTest("Ben")!.Value.Size.X); // the keel and the two cells up to the ramp
        Assert.Contains(_w.Told<ActionRejected>(ben), r => r.Action == "structure" && r.Reason == "@srv.place.no_ship_interior");
    }

    [Fact]
    public void TheSearchAtOnce_EndsAfterSoMuchGround_WhereverThatGroundWas()
    {
        using var cold = new LandingBench("highland");
        using var warm = new LandingBench("highland");
        int found = 0;
        for (int i = 0; i < 6; i++)
        {
            int x = cold.Place.X + (i * 230), z = cold.Place.Z + (i * 90);
            warm.Load(x, z, 72);
            foreach (int chunks in new[] { 0, 4, 16 })
            {
                var a = Search(cold, x, z, chunks);
                Assert.Equal(a, Search(warm, x, z, chunks));
                Assert.True(chunks > 0 || a is null);
                found += a is null ? 0 : 1;
            }
        }

        Assert.NotEqual(0, found);

        static FreeLandingSpot? Search(LandingBench w, int x, int z, int chunks)
        {
            var ada = w.Server.Sessions.Values.FirstOrDefault() ?? w.Server.AddLocalPlayer("Ada");
            w.Server.ServeForTest(ada);
            return w.Server.LandingSpotsForTest.BestNear(ada, new LandingShip(5, 7, -1, 5, 0, 6, 4), x, z, 200, "Ada", chunks);
        }
    }
}
