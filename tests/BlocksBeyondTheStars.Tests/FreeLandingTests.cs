// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>Landing anywhere (#4795) on a real server: the ring, "land here" in its two steps, what stands in the way, and the ship
/// after a restart. The pure rules are in <see cref="LandingSpotRulesTests"/>.</summary>
public sealed class FreeLandingTests
{
    // ---------------- The ring ----------------

    [Fact]
    public void TheRing_ShowsTheSpotUnderTheShip_OnlyWhenItChanges_AndGoesOut()
    {
        using var w = new LandingBench();
        var ada = w.Server.AddLocalPlayer("Ada");
        var (x, z) = w.Place;
        int top = w.Field(x, z, 12);
        w.Hover(ada, x, z, top + 20);

        w.Tick(5);
        var ring = Assert.Single(w.Told<LandingSpotState>(ada));
        Assert.Equal((x, z, top + 1, LandingGrades.Good, (byte)0), (ring.X, ring.Z, ring.DeckY, ring.Grade, ring.Reason));

        ada.Flight.Speed = 30f;
        w.Tick(3);
        Assert.Equal(LandingGrades.Hidden, w.Told<LandingSpotState>(ada)[^1].Grade);
        ada.Flight.Speed = 0f;
        w.Tick(3);
        w.Hover(ada, x, z, top + 100);
        w.Tick(3);
        Assert.Equal(new[] { LandingGrades.Good, LandingGrades.Hidden, LandingGrades.Good, LandingGrades.Hidden },
            w.Told<LandingSpotState>(ada).Select(r => r.Grade));
    }

    [Fact]
    public void TheRing_GoesOut_AlsoWhenThePilotCallsTheLandingOff_AndPullsUpAtOnce()
    {
        using var w = new LandingBench();
        var ada = w.Server.AddLocalPlayer("Ada");
        var (x, z) = w.Place;
        w.Hover(ada, x, z, w.Field(x, z, 12) + 20);
        w.Tick(3);
        Assert.Equal(LandingGrades.Good, Assert.Single(w.Told<LandingSpotState>(ada)).Grade);

        w.Server.HandlePayloadForTest(ada.ConnectionId, NetCodec.Encode(new PadApproachIntent { Kind = PadApproachKinds.Cancel }));
        ada.Flight.Speed = 30f;
        w.Tick(3);

        Assert.Equal(new[] { LandingGrades.Good, LandingGrades.Hidden }, w.Told<LandingSpotState>(ada).Select(r => r.Grade));
    }

    [Fact]
    public void OverAPillar_TheRingShowsThePlaceBesideIt_AndStaysThere()
    {
        using var w = new LandingBench();
        var ada = w.Server.AddLocalPlayer("Ada");
        var (x, z) = w.Place;
        int top = w.Field(x, z, 24);
        for (int y = 1; y <= 8; y++)
        {
            w.Set(x, top + y, z, "stone");
        }

        w.Hover(ada, x, z, top + 20);
        w.Tick(3);
        var ring = Assert.Single(w.Told<LandingSpotState>(ada));
        Assert.Equal(LandingGrades.Good, ring.Grade);
        Assert.InRange(Math.Sqrt(Math.Pow(ring.X - x, 2) + Math.Pow(ring.Z - z, 2)), 1, LandingSpotRules.NearRadius);
        Assert.True(w.Check(ada, ring.X, ring.Z).Ok);

        w.Hover(ada, x, z + 1, top + 20); // as good as before from here: the ring does not jump
        w.Tick(3);
        Assert.Single(w.Told<LandingSpotState>(ada));
    }

    [Fact]
    public void SomebodyUnderTheShip_IsShownInTheRing()
    {
        using var w = new LandingBench();
        var ada = w.Server.AddLocalPlayer("Ada");
        var ben = w.Server.AddLocalPlayer("Ben");
        var (x, z) = w.Place;
        int top = w.Field(x, z, 8);
        w.Load(x, z, 24);
        Stand(ben, x, z, top);
        w.Hover(ada, x, z, top + 20);
        w.Tick(3);

        var ring = w.Told<LandingSpotState>(ada)[^1];
        Assert.True(ring.Grade == LandingGrades.No ? ring.Reason == (byte)LandingRefusal.People : (ring.X, ring.Z) != (x, z));
    }

    // ---------------- The two steps ----------------

    [Fact]
    public void LandHere_FirstHoldsTheSpot_ThenPutsTheShipDown()
    {
        using var w = new LandingBench();
        var ada = w.Server.AddLocalPlayer("Ada");
        var (x, z) = w.Place;
        int top = w.Field(x, z, 12);
        w.Hover(ada, x, z, top + 20);

        var guide = w.Ask(ada, x, z);

        Assert.Equal((LandingGuideKinds.Spot, -1, string.Empty), (guide.Kind, guide.PadIndex, guide.Reason));
        Assert.True(ada.Flight.Airborne);
        Assert.Equal(new FreeLandingSpot(ada.CurrentLocationId, x, top + 1, z), ada.Flight.HeldSpot);
        Assert.Equal(new Vector3i(x, top + 1, z), ada.Flight.StreamTarget);
        Assert.Empty(w.Server.PlacedHullOwnersForTest());

        w.LandHere(ada, x, z, touchDown: true);

        Assert.False(ada.Flight.Airborne);
        Assert.Null(ada.Flight.HeldSpot);
        Assert.Equal(new FreeLandingSpot(ada.CurrentLocationId, x, top + 1, z), ada.AssignedFreeSpot);
        var (origin, size) = w.Server.LandedShipBoundsForTest("Ada");
        Assert.Equal((origin.X + (size.X / 2f), (float)origin.Y, origin.Z + (size.Z / 2f)), (guide.X, guide.Y, guide.Z));
        Assert.True(ada.State.AboardShip);
        Assert.Equal(ada.State.RespawnPoint, ada.State.Position);
    }

    [Fact]
    public void RepeatingTheWish_KeepsTheSpot_AndItRunsOutWithoutThat()
    {
        using var w = new LandingBench();
        var ada = w.Server.AddLocalPlayer("Ada");
        var (x, z) = w.Place;
        int top = w.Field(x, z, 12);
        w.Hover(ada, x, z, top + 20);
        w.Ask(ada, x, z);
        var held = ada.Flight.HeldSpot;

        w.Tick(1, 60);
        w.Ask(ada, x, z);
        w.Tick(1, 60);
        Assert.Equal(held, ada.Flight.HeldSpot);
        w.Tick(2, 31);
        Assert.Null(ada.Flight.HeldSpot);
        Assert.Null(ada.Flight.StreamTarget);
    }

    [Fact]
    public void ASpotLostOnTheWay_GetsTheNextOne_WithTheReason()
    {
        using var w = new LandingBench();
        var ada = w.Server.AddLocalPlayer("Ada");
        var (x, z) = w.Place;
        int top = w.Field(x, z, 24);
        w.Hover(ada, x, z, top + 20);
        w.Ask(ada, x, z);
        for (int y = 1; y <= 6; y++)
        {
            w.Set(x, top + y, z, "stone");
        }

        w.LandHere(ada, x, z, touchDown: true);

        Assert.True(ada.Flight.Airborne);
        var guide = w.Told<LandingGuide>(ada)[^1];
        Assert.Equal(LandingGuideKinds.Spot, guide.Kind);
        Assert.StartsWith("@srv.flight.reason.", guide.Reason);
        var next = Assert.NotNull(ada.Flight.HeldSpot);
        Assert.NotEqual((x, z), (next.X, next.Z));
        w.LandHere(ada, next.X, next.Z, touchDown: true);
        Assert.Equal(next, ada.AssignedFreeSpot);
    }

    [Theory]
    [InlineData(40, 20)] // too far beside
    [InlineData(0, 200)] // too high
    public void FromTooFarAway_TheShipIsLedOnce_More(int beside, int up)
    {
        using var w = new LandingBench();
        var ada = w.Server.AddLocalPlayer("Ada");
        var (x, z) = w.Place;
        int top = w.Field(x, z, 12);
        w.Hover(ada, x, z, top + 20);
        w.Ask(ada, x, z);
        w.Hover(ada, x + beside, z, top + up);

        w.LandHere(ada, x, z, touchDown: true);

        Assert.True(ada.Flight.Airborne);
        Assert.Equal(2, w.Told<LandingGuide>(ada).Count);
        Assert.NotNull(ada.Flight.HeldSpot);
    }

    [Theory]
    [InlineData(200, false)]
    [InlineData(5000, false)]
    [InlineData(200, true)]
    public void ATouchDownFarFromTheShip_LoadsNoGround(int beside, bool held)
    {
        using var w = new LandingBench();
        var ada = w.Server.AddLocalPlayer("Ada");
        var (x, z) = w.Place;
        w.Hover(ada, x, z, w.Server.SurfaceHeightForTest(x, z) + 30);
        if (held)
        {
            ada.Flight.HeldSpot = new FreeLandingSpot(ada.CurrentLocationId, x + beside, w.Server.SurfaceHeightForTest(x + beside, z) + 1, z);
            ada.Flight.HeldSpotUntil = double.MaxValue;
        }

        int before = w.Server.World.LoadedChunkCount;
        for (int i = 0; i < 5; i++)
        {
            w.LandHere(ada, x + beside + (held ? 0 : 40 * i), z, touchDown: true);
        }

        Assert.Equal(before, w.Server.World.LoadedChunkCount);
        Assert.True(ada.Flight.Airborne);
        Assert.Equal(held, ada.Flight.HeldSpot is not null);
    }

    [Fact]
    public void ASearch_KeepsToItsBudget_FromTheRankingOn_AndStillFindsAPlace()
    {
        using var w = new LandingBench();
        var ada = w.Server.AddLocalPlayer("Ada");
        var (x, z) = w.Place;
        w.Hover(ada, x, z, w.Server.SurfaceHeightForTest(x, z) + 30);
        w.LandHere(ada, x + 200, z);
        var search = Assert.IsType<LandingSearch>(ada.Flight.Search);
        w.Server.LandingSpotsForTest.SearchBudgetMsForTest = 0;

        int most = 0, ticks = 0;
        for (; ada.Flight.Search is not null && ticks < 20000; ticks++)
        {
            int before = search.Next;
            w.Tick(1, 0.0001);
            most = Math.Max(most, search.Next - before);
        }

        Assert.Equal(1, most);
        Assert.Equal(LandingGuideKinds.Spot, Assert.Single(w.Told<LandingGuide>(ada)).Kind);
    }

    [Fact]
    public void AWishTooFarFromTheShip_OrNoNumber_DoesNothingBad()
    {
        using var w = new LandingBench();
        var ada = w.Server.AddLocalPlayer("Ada");
        var (x, z) = w.Place;
        w.Hover(ada, x, z, w.Server.SurfaceHeightForTest(x, z) + 30);

        Assert.Equal((LandingGuideKinds.None, "@srv.flight.reason.nospot"), (w.Ask(ada, x + 450, z) is var g ? g.Kind : (byte)9, w.Told<LandingGuide>(ada)[^1].Reason));
        w.Server.LandingSpotsForTest.LandHere(ada, new LandHereIntent { X = float.NaN, Z = 1f });
        w.Server.LandingSpotsForTest.LandHere(ada, new LandHereIntent { X = float.PositiveInfinity, Z = 1f, TouchDown = true });
        Assert.Single(w.Told<LandingGuide>(ada));
        Assert.True(ada.Flight.Airborne);
    }

    // ---------------- Farther away ----------------

    [Fact]
    public void AmongStrangersHouses_TheShipIsLedFartherAway_AndNothingOfTheirsIsTouched()
    {
        using var w = new LandingBench();
        var ada = w.Server.AddLocalPlayer("Ada");
        w.Server.AddLocalPlayer("Ben");
        var (x, z) = w.Place;
        int top = w.Field(x, z, 28);
        var walls = new List<Vector3i>();
        for (int dx = -28; dx <= 28; dx += 4)
        {
            for (int dz = -28; dz <= 28; dz += 4)
            {
                var wall = new Vector3i(x + dx, top + 1, z + dz);
                w.Set(wall.X, wall.Y, wall.Z, "stone", owner: "Ben");
                walls.Add(wall);
            }
        }

        Assert.NotEqual(LandingRefusal.None, w.Check(ada, x, z).Refusal);
        w.Hover(ada, x, z, top + 30);
        var guide = w.Ask(ada, x, z);

        Assert.Equal((LandingGuideKinds.Spot, "@srv.flight.guide_spot"), (guide.Kind, guide.Reason));
        var spot = Assert.NotNull(ada.Flight.HeldSpot);
        Assert.InRange(Math.Sqrt(Math.Pow(spot.X - x, 2) + Math.Pow(spot.Z - z, 2)), LandingSpotRules.NearRadius, LandingSpotRules.FarRadius);
        w.Hover(ada, spot.X, spot.Z, spot.DeckY + 20);
        w.LandHere(ada, spot.X, spot.Z, touchDown: true);
        Assert.Equal(spot, ada.AssignedFreeSpot);
        Assert.All(walls, c => Assert.Equal(LandingBench.Block("stone").Value, w.At(c.X, c.Y, c.Z)));
    }

    [Fact]
    public void OnesOwnWalls_AreNoReason_ButStrangersAre()
    {
        using var w = new LandingBench();
        var ada = w.Server.AddLocalPlayer("Ada");
        var ben = w.Server.AddLocalPlayer("Ben");
        var (x, z) = w.Place;
        int top = w.Field(x, z, 12);
        w.Set(x + 6, top + 1, z, "stone", owner: "Ada");

        Assert.Equal(LandingRefusal.None, w.Check(ada, x, z).Refusal);
        Assert.Equal(LandingRefusal.Built, w.Check(ben, x, z).Refusal);
    }

    [Fact]
    public void OverTheOcean_TheShipIsLedToAPad()
    {
        using var w = new LandingBench("ocean");
        var ada = w.Server.AddLocalPlayer("Ada");
        var (x, z) = OpenSea(w);
        int sea = w.Server.World.Generator.SeaLevel(w.Server.World.Planet);
        w.Load(x, z, 24);
        w.Hover(ada, x, z, sea + 20);
        w.Tick(2);
        var ring = w.Told<LandingSpotState>(ada)[^1];
        Assert.Equal((LandingGrades.No, (byte)LandingRefusal.Water), (ring.Grade, ring.Reason));

        var guide = w.Ask(ada, x, z);

        Assert.Equal((LandingGuideKinds.Pad, "@srv.flight.guide_pad"), (guide.Kind, guide.Reason));
        Assert.InRange(guide.PadIndex, 0, w.Server.LandingPadCenters.Count - 1);
        var pad = w.Server.LandingPadForTest(guide.PadIndex);
        Assert.InRange(guide.X, pad.X - 1, pad.X + 1);
        Assert.True(guide.Y > pad.Y);
    }

    [Fact]
    public void AGasWorld_HasDecksOnly()
    {
        using var w = new LandingBench("gas_giant");
        var ada = w.Server.AddLocalPlayer("Ada");
        var pad = w.Server.LandingPadForTest(0);
        w.Hover(ada, pad.X + 40, pad.Z, pad.Y + 20);
        w.Tick(2);
        Assert.Equal((byte)LandingRefusal.DecksOnly, w.Told<LandingSpotState>(ada)[^1].Reason);
        Assert.Equal(LandingRefusal.DecksOnly, w.Check(ada, pad.X, pad.Z).Refusal);

        Assert.Equal(LandingGuideKinds.Pad, w.Ask(ada, pad.X + 40, pad.Z).Kind);
        w.LandHere(ada, pad.X + 40, pad.Z, touchDown: true);
        Assert.True(ada.Flight.Airborne);
        Assert.Null(ada.AssignedFreeSpot);
    }

    [Fact]
    public void AFloatingIsland_IsAPlaceToLand()
    {
        using var w = new LandingBench("skylands");
        var ada = w.Server.AddLocalPlayer("Ada");
        var gen = w.Server.World.Generator;
        var planet = w.Server.World.Planet;
        var landed = false;
        for (int x = 0; x < w.Around && !landed; x += 6)
        {
            for (int z = -300; z <= 300 && !landed; z += 6)
            {
                int island = gen.FloatingIslandTop(planet, x, z);
                if (island == int.MinValue || new[] { (-4, -5), (4, -5), (-4, 5), (4, 5) }.Any(o => Math.Abs((long)gen.FloatingIslandTop(planet, x + o.Item1, z + o.Item2) - island) > 1))
                {
                    continue;
                }

                w.Hover(ada, x, z, island + 20);
                w.LandHere(ada, x, z);
                w.Tick(10, 0.1);
                if (ada.Flight.HeldSpot is { } spot && spot.X == x && spot.Z == z)
                {
                    w.LandHere(ada, x, z, touchDown: true);
                    Assert.Equal(spot, ada.AssignedFreeSpot);
                    Assert.InRange(spot.DeckY, island, island + 4);
                    Assert.True(spot.DeckY > gen.SurfaceHeight(planet, x, z) + 8);
                    landed = true;
                }
            }
        }

        Assert.True(landed, "no island carried a ship");
    }

    // ---------------- Who else is there ----------------

    [Fact]
    public void TwoPilotsOnOneSpot_TheSecondGetsAnother()
    {
        using var w = new LandingBench();
        var ada = w.Server.AddLocalPlayer("Ada");
        var ben = w.Server.AddLocalPlayer("Ben");
        var (x, z) = w.Place;
        int top = w.Field(x, z, 26);
        w.Hover(ada, x, z, top + 20);
        w.Hover(ben, x, z, top + 25);

        w.Ask(ada, x, z);
        Assert.Equal(LandingRefusal.Ship, w.Check(ben, x, z).Refusal);
        w.Ask(ben, x, z);
        var a = Assert.NotNull(ada.Flight.HeldSpot);
        var b = Assert.NotNull(ben.Flight.HeldSpot);
        w.LandHere(ben, x, z, touchDown: true);
        w.LandHere(ada, x, z, touchDown: true);

        Assert.Equal((a, b), (ada.AssignedFreeSpot, ben.AssignedFreeSpot));
        var (oa, sa) = w.Server.LandedShipBoundsForTest("Ada");
        var (ob, sb) = w.Server.LandedShipBoundsForTest("Ben");
        Assert.True(Math.Max(Gap(oa.X, sa.X, ob.X, sb.X), Gap(oa.Z, sa.Z, ob.Z, sb.Z)) >= LandingSpotRules.ShipMargin);

        static int Gap(int a, int la, int b, int lb) => a < b ? b - (a + la) : a - (b + lb);
    }

    [Fact]
    public void ThePlaceOfAPilotInSpace_StaysTheirs()
    {
        using var w = new LandingBench();
        var ada = w.Server.AddLocalPlayer("Ada");
        var ben = w.Server.AddLocalPlayer("Ben");
        var (x, z) = w.Place;
        int top = w.Field(x, z, 26);
        w.Land(ada, x, z, top);
        w.Server.EnterSpace("Ada");

        Assert.Equal(LandingRefusal.Ship, w.Check(ben, x, z).Refusal);
    }

    [Fact]
    public void PeopleAndEmptyVehiclesUnderTheShip_StandBesideItAfterwards()
    {
        using var w = new LandingBench();
        var ada = w.Server.AddLocalPlayer("Ada");
        var ben = w.Server.AddLocalPlayer("Ben");
        var (x, z) = w.Place;
        int top = w.Field(x, z, 14);
        Stand(ben, x, z + 3, top);
        ben.State.Inventory.Add("speeder", 1, 1);
        ben.State.SuitEnergy = 100f;
        string bike = w.Server.DeploySpeederForTest("Ben");
        var parked = ben.State.DeployedSpeeders.Single(s => s.Id == bike);
        (parked.X, parked.Y, parked.Z) = (x + 1.5f, top + 1, z + 1.5f);
        Stand(ben, x, z, top);

        w.Hover(ada, x, z, top + 20);
        w.Ask(ada, x, z);
        w.LandHere(ada, x, z, touchDown: true);

        Assert.False(ada.Flight.Airborne);
        var (origin, size) = w.Server.LandedShipBoundsForTest("Ada");
        AssertOutside(ben.State.Position);
        AssertOutside(w.Server.SpeederSnapshots.Single(s => s.Id == bike).Pos);
        Assert.Equal(top + 1, ben.State.Position.Y);
        Assert.Contains(w.Told<RespawnNotice>(ben), n => n.X == ben.State.Position.X && n.Z == ben.State.Position.Z && !n.Died);

        void AssertOutside(Vector3f p) => Assert.False(p.X > origin.X && p.X < origin.X + size.X && p.Z > origin.Z && p.Z < origin.Z + size.Z, $"{p} is under the ship at {origin}");
    }

    // ---------------- The edges of the map ----------------

    [Fact]
    public void OverTheSeamInX_AShipLands_AndKeepsOthersAway()
    {
        using var w = new LandingBench();
        var ada = w.Server.AddLocalPlayer("Ada");
        var ben = w.Server.AddLocalPlayer("Ben");
        int z = w.Place.Z + 80, top = w.Field(0, z, 24);
        var spot = w.Land(ada, w.Around - 1, z, top);

        Assert.Equal((w.Around - 1, top + 1), (spot.X, spot.DeckY));
        Assert.Equal(LandingRefusal.Ship, w.Check(ben, 6, z).Refusal);
        Assert.Equal(LandingRefusal.None, w.Check(ben, 16, z).Refusal);
        Assert.Equal(w.Check(ben, 16, z), w.Check(ben, 16 - w.Around, z));
    }

    [Fact]
    public void AtThePole_NoShipLands()
    {
        using var w = new LandingBench();
        var ada = w.Server.AddLocalPlayer("Ada");
        int x = w.Place.X, half = w.Period / 2;
        w.Field(x, half - 10, 8);

        Assert.Equal(LandingRefusal.Pole, w.Check(ada, x, half - 10).Refusal);
        Assert.Equal(LandingRefusal.Pole, w.Check(ada, x, half - 10 - w.Period).Refusal);
        w.Hover(ada, x, half - 10, 200);
        Assert.NotEqual(LandingGuideKinds.None, w.Ask(ada, x, half - 10).Kind); // led away from the seam, or to a pad
        Assert.True(ada.Flight.HeldSpot is not { } spot || half - Math.Abs(spot.Z) >= LandingSpotRules.SeamMargin);
    }

    // ---------------- Buildings, pads, old worlds ----------------

    [Theory]
    [InlineData(null)]
    [InlineData(WorldDescription.RefinedStructuresGeneration)] // roofs with slopes (#4819)
    [InlineData(37)]
    [InlineData(5)]
    [InlineData(0)]
    public void OldAndNewWorlds_LandTheSame_AndKeepClearOfPadsAndBuildings(int? generation)
    {
        using var w = new LandingBench("varied", c =>
        {
            c.World.TerrainGeneration = generation ?? c.World.TerrainGeneration;
            c.PlaceSettlements = true;
        });
        var ada = w.Server.AddLocalPlayer("Ada");
        var (x, z) = w.Place;
        var pad = w.Server.LandingPadForTest(0);
        w.Load(pad.X, pad.Z, 24);
        Assert.Equal(LandingRefusal.Pad, w.Check(ada, pad.X, pad.Z).Refusal);

        int top = w.Field(x, z, 12);
        var spot = w.Land(ada, x, z, top);
        Assert.Equal(top + 1, spot.DeckY);
        foreach (var box in w.Server.FootprintsForTest.Where(e => e.Kind is not (StructureTypeRules.Pad or StructureTypeRules.Underground or StructureTypeRules.WreckSite)).Take(3))
        {
            int roof = w.Field(box.Cx, box.Cz, 6, raise: 30);
            Assert.NotEqual(LandingRefusal.None, w.Check(ada, box.Cx, box.Cz).Refusal);
            Assert.True(roof > 0);
        }
    }

    // ---------------- After a restart ----------------

    [Fact]
    public void AfterARestart_TheShipStandsAsBefore_AndNobodyHearsAnything()
    {
        using var w = new LandingBench();
        var ada = w.Server.AddLocalPlayer("Ada");
        var (x, z) = w.Place;
        int top = w.Field(x, z, 12);
        for (int dz = -3; dz <= 3; dz++)
        {
            w.Set(x + 2, top, z + dz, string.Empty); // a slope: two of the legs are longer
            w.Set(x + 2, top - 1, z + dz, string.Empty);
        }

        var spot = w.Land(ada, x, z, top);
        var legs = w.Server.LandingGearForTest("Ada")!.Legs;
        var hull = w.Server.LandedShipBoundsForTest("Ada");

        w.Reopen();
        ada = w.Server.AddLocalPlayer("Ada");

        Assert.Equal(spot, ada.AssignedFreeSpot);
        Assert.Equal(hull, w.Server.LandedShipBoundsForTest("Ada"));
        Assert.Equal(legs, w.Server.LandingGearForTest("Ada")!.Legs);
        w.Tick();
        Assert.DoesNotContain(w.Told<ServerMessage>(ada), m => m.Text.StartsWith("@srv.flight.", StringComparison.Ordinal));
    }

    [Fact]
    public void WhoLeftTheGameUnderTheirShip_ComesBackBesideIt()
    {
        using var w = new LandingBench();
        var ada = w.Server.AddLocalPlayer("Ada");
        var (x, z) = w.Place;
        int top = w.Field(x, z, 14);
        var spot = w.Land(ada, x, z, top);
        Stand(ada, x, z, top);

        w.Reopen();
        ada = w.Server.AddLocalPlayer("Ada");

        Assert.Equal(spot, ada.AssignedFreeSpot);
        var (origin, size) = w.Server.LandedShipBoundsForTest("Ada");
        var at = ada.State.Position;
        Assert.False(at.X > origin.X && at.X < origin.X + size.X && at.Z > origin.Z && at.Z < origin.Z + size.Z, $"{at} is under the ship at {origin}");
        Assert.InRange(at.X, x - 12, x + 12);
        Assert.InRange(at.Z, z - 12, z + 12);
    }

    [Fact]
    public void AShipOnAPad_LeavesWhoIsInACellarBelowAlone()
    {
        using var w = new LandingBench();
        var ada = w.Server.AddLocalPlayer("Ada");
        var ben = w.Server.AddLocalPlayer("Ben");
        var origin = w.Server.LandedShipBoundsForTest("Ada").Origin;
        int x = origin.X + 2, z = origin.Z + 2;
        for (int y = origin.Y - 5; y <= origin.Y - 1; y++)
        {
            w.Set(x, y, z, y > origin.Y - 3 ? "stone" : string.Empty);
        }

        ben.State.AboardShip = false;
        ben.State.Position = new Vector3f(x + 0.5f, origin.Y - 4, z + 0.5f);
        w.Hover(ada, x, z, origin.Y + 30);
        w.Server.ReparkForTest(ada);

        Assert.Equal(origin, w.Server.LandedShipBoundsForTest("Ada").Origin);
        Assert.Equal(new Vector3f(x + 0.5f, origin.Y - 4, z + 0.5f), ben.State.Position);
    }

    [Fact]
    public void AShipWingToWingWithTheParkedOne_DoesNotMoveIt_ButOneInItDoes()
    {
        using var w = new LandingBench();
        var ada = w.Server.AddLocalPlayer("Ada");
        var ben = w.Server.AddLocalPlayer("Ben");
        var (x, z) = w.Place;
        int top = w.Field(x, z, 30);
        var spot = w.Land(ada, x, z, top);
        var hull = w.Server.PlacedHullForTest("Ada", construction: false)!;
        var size = LandingSpotSystem.SizeOf(hull);
        int wings = size.MaxX - (size.Width - 1) - size.MinX;

        ben.HoldFreeSpot(spot with { X = x + size.Width + wings }); // closer than a landing would be let
        w.Server.ReparkForTest(ben);
        w.Server.ServeForTest(ada);

        Assert.Equal(x + size.Width + wings, ben.AssignedFreeSpot?.X);
        Assert.True(w.Server.LandingSpotsForTest.StillStands(spot, hull, "Ada"));
        Assert.False(w.Server.LandingSpotsForTest.StillStands(spot with { X = x + wings + 1 }, hull, "Ada"));
    }

    [Fact]
    public void WhatWasBuiltAroundAParkedShip_DoesNotMoveIt()
    {
        using var w = new LandingBench();
        var ada = w.Server.AddLocalPlayer("Ada");
        var (x, z) = w.Place;
        int top = w.Field(x, z, 14);
        var spot = w.Land(ada, x, z, top);
        var (origin, size) = w.Server.LandedShipBoundsForTest("Ada");
        for (int dx = -8; dx <= 8; dx++)
        {
            for (int dz = -9; dz <= 9; dz++)
            {
                w.Set(x + dx, origin.Y + size.Y + 3, z + dz, "stone", owner: "Ada"); // a hangar roof
                if (Math.Abs(dx) == 8)
                {
                    w.Set(x + dx, top + 2, z + dz, "stone", owner: "Ben"); // a stranger's fence
                }
            }
        }

        w.Set(x, top + 1, z, "stone", owner: "Ada"); // a crate between the legs
        w.Set(x + 1, top + 1, z, "water");

        w.Reopen();
        ada = w.Server.AddLocalPlayer("Ada");

        Assert.Equal(spot, ada.AssignedFreeSpot);
        Assert.Equal(origin, w.Server.LandedShipBoundsForTest("Ada").Origin);
        Assert.Equal(LandingBench.Block("stone").Value, w.At(x, origin.Y + size.Y + 3, z));
        Assert.Equal(LandingBench.Block("stone").Value, w.At(x, top + 1, z));
    }

    [Fact]
    public void AWallInTheHull_MovesTheShipALittle_WithItsPilotAboard_AndTheWallStays()
    {
        using var w = new LandingBench();
        var ada = w.Server.AddLocalPlayer("Ada");
        var (x, z) = w.Place;
        int top = w.Field(x, z, 26);
        var spot = w.Land(ada, x, z, top);
        var walls = Enumerable.Range(2, 4).Select(y => new Vector3i(x, top + y, z)).ToList();
        walls.ForEach(c => w.Set(c.X, c.Y, c.Z, "stone", owner: "Ada"));

        w.Reopen();
        ada = w.Server.AddLocalPlayer("Ada");

        var now = Assert.NotNull(ada.AssignedFreeSpot);
        Assert.NotEqual(spot, now);
        Assert.InRange(Math.Sqrt(Math.Pow(now.X - x, 2) + Math.Pow(now.Z - z, 2)), 1, LandingSpotRules.NearRadius);
        w.Tick();
        Assert.Single(w.Told<ServerMessage>(ada), m => m.Text == "@srv.flight.spot_moved");
        var (origin, size) = w.Server.LandedShipBoundsForTest("Ada");
        Assert.Equal(now.DeckY + 1, origin.Y);
        Assert.InRange(ada.State.Position.X, origin.X, origin.X + size.X);
        Assert.InRange(ada.State.Position.Z, origin.Z, origin.Z + size.Z);
        Assert.All(walls, c => Assert.Equal(LandingBench.Block("stone").Value, w.At(c.X, c.Y, c.Z)));
        var second = now;
        w.Reopen();
        Assert.Equal(second, w.Server.AddLocalPlayer("Ada").AssignedFreeSpot); // and there it stays
    }

    [Fact]
    public void WithNoPlaceLeft_TheShipGoesToAPad()
    {
        using var w = new LandingBench("ocean");
        var ada = w.Server.AddLocalPlayer("Ada");
        var (x, z) = OpenSea(w);
        ada.HoldFreeSpot(new FreeLandingSpot(ada.CurrentLocationId, x, 400, z)); // the island it stood on is gone

        w.Reopen();
        ada = w.Server.AddLocalPlayer("Ada");

        Assert.Null(ada.AssignedFreeSpot);
        Assert.True(ada.AssignedPadIndex >= 0);
        w.Tick();
        Assert.Single(w.Told<ServerMessage>(ada), m => m.Text == "@srv.flight.spot_gone_pad");
        Assert.Contains("Ada", w.Server.PlacedHullOwnersForTest());
    }

    private static void Stand(PlayerSession who, int x, int z, int top)
    {
        who.State.AboardShip = false;
        who.State.Position = new Vector3f(x + 0.5f, top + 1, z + 0.5f);
    }

    /// <summary>A column with nothing but deep water 250 blocks around it.</summary>
    private static (int X, int Z) OpenSea(LandingBench w)
    {
        var gen = w.Server.World.Generator;
        var planet = w.Server.World.Planet;
        int sea = gen.SeaLevel(planet);
        for (int x = 0; x < w.Around; x += 60)
        {
            for (int z = -(w.Period / 4); z <= w.Period / 4; z += 60)
            {
                if (Enumerable.Range(-8, 17).All(i => Enumerable.Range(-8, 17).All(k => gen.SurfaceHeight(planet, x + (i * 28), z + (k * 28)) < sea)))
                {
                    return (x, z);
                }
            }
        }

        throw new InvalidOperationException("no open sea");
    }
}
