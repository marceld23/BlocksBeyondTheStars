// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;
using SvSession = BlocksBeyondTheStars.GameServer.PlayerSession;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4669, a player report: "the door did not adapt to my rebuilt ship". The hatch of a ready-made ship follows its hull —
/// wider, narrower, somewhere else in the wall, gone and back again — and its owner can take it out. Checked on the ship of
/// the report (the Guardian drone, a hatch one cell wide) and on the starter ship (three cells wide).
/// </summary>
public sealed class ShipHatchFollowsHullTests : IDisposable
{
    private const string Ship = "ship:Pilot";
    private const string Starter = "starter";
    private const string Drone = "guardian_drone";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_hatchfollow_" + Guid.NewGuid().ToString("N"));
    private readonly RecordingTransport _t = new();
    private SqliteWorldRepository? _repo;
    private string _home = string.Empty; // the body the ship stands on

    public void Dispose()
    {
        _repo?.Dispose();
        _t.Dispose();
        try
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }
        catch
        {
            // best-effort temp cleanup
        }
    }

    // ---------------- Helpers ----------------

    /// <summary>The world, started (or started again: the save of the last start is closed and read back).</summary>
    private SvGameServer Started()
    {
        _repo?.Dispose();
        _repo = new SqliteWorldRepository(new SaveGamePaths(_root, "hatch"));
        var config = new ServerConfig
        {
            WorldName = "hatch",
            Seed = 7,
            StartPlanet = "rocky",
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = true,
        };
        config.Rules.FreeSpaceFlight = true;
        config.Rules.SpaceNpcEnemies = AlienActivity.Off;
        var server = new SvGameServer(config, TestContent.Shared, _t, _repo);
        server.Start();
        return server;
    }

    private (SvGameServer Server, SvSession Pilot) Landed(string ship)
    {
        var server = Started();
        var pilot = server.AddLocalPlayer("Pilot");
        pilot.State.InstantBuild = true;
        _home = pilot.CurrentLocationId;
        if (ship != Starter)
        {
            server.FlyShipForTest("Pilot", ship);
        }

        return (server, pilot);
    }

    /// <summary>The ship's cabin in space, with the pilot at the hatch.</summary>
    private static void GoInside(SvGameServer server, SvSession pilot)
    {
        if (!server.InShipInterior("Pilot"))
        {
            if (!server.InSpace("Pilot"))
            {
                server.EnterSpace("Pilot");
            }

            server.EnterShipInterior("Pilot");
        }

        Assert.True(server.InShipInterior("Pilot"));
        var (origin, _) = server.LandedShipBoundsForTest("Pilot");
        pilot.State.Position = Centre(origin, HatchX(server), 1, 1);
    }

    private void Land(SvGameServer server)
    {
        server.LandOnBody("Pilot", _home);
        Assert.False(server.InSpace("Pilot"));
        Assert.False(server.InShipInterior("Pilot"));
    }

    private static void GoOutside(SvGameServer server, SvSession pilot)
    {
        server.StartEvaFromShip("Pilot");
        Assert.True(pilot.State.InEva);
    }

    private static Vector3f Centre(Vector3i origin, int x, int y, int z) => new(origin.X + x + 0.5f, origin.Y + y, origin.Z + z + 0.5f);

    /// <summary>The x of the hatch in the design: the middle of the ship's rear wall.</summary>
    private static int HatchX(SvGameServer server) => (server.LandedShipBoundsForTest("Pilot").Size.X - 1) / 2;

    private static void Mine(SvGameServer server, int x, int y, int z = 0)
        => server.HandleStructureEditForTest("Pilot", new StructureEditIntent { StructureId = Ship, X = x, Y = y, Z = z, Mine = true });

    private static void Build(SvGameServer server, int x, int y, int z = 0, string item = "iron_wall")
        => server.HandleStructureEditForTest("Pilot", new StructureEditIntent { StructureId = Ship, X = x, Y = y, Z = z, ItemKey = item });

    private static void Column(Action<int> cell)
    {
        for (int y = 3; y >= 1; y--)
        {
            cell(y);
        }
    }

    /// <summary>The hatch as (first, last) cell of its doorway in the rear wall, or null. Read from the ship as it is saved,
    /// so every use of this is a rebuild from the stored edits too.</summary>
    private static (int First, int Last)? Hatch(SvGameServer server)
    {
        var s = server.BuildShipStructureForTest("Pilot");
        var rear = s.DoorCells.Where(c => c.Z == 0).Select(c => s.Hatches?.At(c)).OfType<HullHatch>().ToList();
        Assert.True(rear.Count <= 1);
        return rear.Count == 0 ? null : (rear[0].Cell!.Value.X + rear[0].Fit.Lo, rear[0].Cell!.Value.X + rear[0].Fit.Hi);
    }

    /// <summary>The same, from the doors the world the player stands in has registered.</summary>
    private static (int First, int Last)? HangingHatch(SvGameServer server)
    {
        var (origin, _) = server.LandedShipBoundsForTest("Pilot");
        var rear = server.DoorFits.Where(d => d.AxisX && d.Kind == "energy" && (int)Math.Floor(d.Pos.Z) == origin.Z
            && Math.Abs(d.Pos.X - origin.X) < 20).ToList();
        if (rear.Count == 0)
        {
            return null;
        }

        var door = Assert.Single(rear);
        int first = (int)Math.Round(door.Pos.X - (door.Width / 2f)) - origin.X;
        return (first, first + (int)Math.Round(door.Width) - 1);
    }

    /// <summary>The columns of the hatch the flight view was last told about.</summary>
    private List<int> SentHatchColumns()
        => _t.Messages().OfType<SpaceShipDesign>().Last(d => d.Id == Ship).HatchX.Distinct().OrderBy(x => x).ToList();

    private static bool CabinSealed(SvGameServer server) => server.ShipCellSealedForTest("Pilot", HatchX(server), 1, 1);

    private static Vector3i AimedHatch(SvGameServer server)
    {
        var (origin, _) = server.LandedShipBoundsForTest("Pilot");
        var near = Centre(origin, HatchX(server), 1, 0);
        var door = server.DoorSnapshots.OrderBy(d => d.Pos.DistanceSquared(near)).First();
        return new Vector3i((int)Math.Floor(door.Pos.X), (int)Math.Floor(door.Pos.Y), (int)Math.Floor(door.Pos.Z));
    }

    private static void WorldMine(SvGameServer server, SvSession who, Vector3i cell)
        => server.HandlePayloadForTest(who.ConnectionId, NetCodec.Encode(new MineBlockIntent { X = cell.X, Y = cell.Y, Z = cell.Z }));

    private List<string> Answers(SvSession who, Action act)
    {
        int before = _t.Sent.Count;
        act();
        var mine = _t.Sent.Skip(before).Where(s => s.Conn == who.ConnectionId).Select(s => s.Msg).ToList();
        return mine.OfType<ActionRejected>().Select(r => r.Reason).Concat(mine.OfType<ServerMessage>().Select(m => m.Text)).ToList();
    }

    /// <summary>Takes the hatch out from where the player stands (at the parked ship, or in its cabin).</summary>
    private void TakeOut(SvGameServer server, SvSession pilot)
    {
        server.Tick(0.6); // past the moment in which a hatch that just came back cannot be taken
        server.Tick(0.6);
        var (origin, _) = server.LandedShipBoundsForTest("Pilot");
        pilot.State.Position = Centre(origin, HatchX(server), 1, 1);
        int had = pilot.State.Inventory.CountOf("door_energy");
        Assert.Equal(new[] { "@srv.ship.hatch_taken" }, Answers(pilot, () => WorldMine(server, pilot, AimedHatch(server))));
        Assert.Equal(had + 1, pilot.State.Inventory.CountOf("door_energy"));
        Assert.Null(HangingHatch(server));
        Assert.Null(Hatch(server));
    }

    /// <summary>The ship works in this state: it starts, lets its pilot in, out on a spacewalk and in again, he breathes in
    /// the cabin, and it lands.</summary>
    private void AssertInAndOut(SvGameServer server, SvSession pilot)
    {
        GoInside(server, pilot);
        pilot.State.Oxygen = 50f;
        server.Tick(0.5);
        Assert.True(server.InShipInterior("Pilot"));
        Assert.True(pilot.State.AboardShip);
        Assert.False(pilot.State.InEva);
        Assert.True(pilot.State.Oxygen > 50f, "the cabin breathes");

        GoOutside(server, pilot);
        server.EnterShipInterior("Pilot");
        Assert.True(server.InShipInterior("Pilot"));
        server.ExitShipToFlight("Pilot");
        Assert.True(server.InSpace("Pilot"));
        Land(server);
    }

    // ---------------- The untouched ship ----------------

    [Theory]
    [InlineData(null)]
    [InlineData("ship_scout")]
    [InlineData("ship_corvette")]
    [InlineData("ship_hauler")]
    [InlineData("ship_courier")]
    [InlineData("ship_thunderbolt")]
    [InlineData("ship_deathblock")]
    [InlineData("ship_hammerhead")]
    [InlineData("ship_guardian_drone")]
    public void AnUntouchedShip_KeepsEveryDoorItsDesignHas(string? layoutKey)
    {
        var content = TestContent.Fresh();
        content.GetShip("starter")!.Layout = layoutKey;
        _repo = new SqliteWorldRepository(new SaveGamePaths(_root, "design"));
        var config = new ServerConfig { WorldName = "design", Seed = 1, AutoSaveIntervalMinutes = 9999, PlaceStarterShip = true };
        var server = new SvGameServer(config, content, _t, _repo);
        server.Start();
        server.AddLocalPlayer("Pilot");
        var s = server.BuildShipStructureForTest("Pilot");

        void AssertAsDesigned()
        {
            Assert.All(s.DoorCells, c =>
            {
                var old = DoorProbe.Measure((x, y, z) => !s.Get(new Vector3i(x, y, z)).IsAir, c.X, c.Y, c.Z, c.Z == 0 ? true : null);
                var now = s.Hatches!.At(c)!.Fit;
                Assert.Equal((old.AxisX, old.Lo, old.Hi), (now.AxisX, now.Lo, now.Hi));
            });
        }

        var doors = s.DoorCells.ToList();
        Assert.NotEmpty(doors);
        AssertAsDesigned();
        s.Hatches!.Sync(); // measured again in the same hull: nothing moves
        Assert.False(s.Hatches.Changed);
        Assert.Equal(doors, s.DoorCells);
        AssertAsDesigned();
    }

    // ---------------- The hatch follows the hull ----------------

    [Theory]
    [InlineData(Starter)]
    [InlineData(Drone)]
    public void AWiderOpening_IsFilledWhole_InFlight_InTheCabin_AndAfterLanding(string ship)
    {
        var (server, pilot) = Landed(ship);
        var design = Hatch(server)!.Value;
        GoInside(server, pilot);
        Assert.Equal(design, HangingHatch(server));
        GoOutside(server, pilot);

        Column(y => Mine(server, 0, y)); // the wall between the hatch and the corner

        Assert.Equal((0, design.Last), Hatch(server));
        Assert.Equal(Enumerable.Range(0, design.Last + 1), SentHatchColumns());
        GoInside(server, pilot);
        Assert.Equal((0, design.Last), HangingHatch(server));
        Assert.True(CabinSealed(server));
        server.ExitShipToFlight("Pilot");
        Land(server);
        Assert.Equal((0, design.Last), HangingHatch(server));
        Assert.True(CabinSealed(server));
        AssertInAndOut(server, pilot);
    }

    [Theory]
    [InlineData(Starter)]
    [InlineData(Drone)]
    public void ANarrowerOpening_IsFilledWhole_AndTheHatchMovesOutOfAWalledUpCell(string ship)
    {
        var (server, pilot) = Landed(ship);
        int middle = HatchX(server);
        GoInside(server, pilot);
        GoOutside(server, pilot);
        Column(y => Mine(server, 0, y));
        GoInside(server, pilot);
        Assert.True(CabinSealed(server));

        // Build the design's own hatch column up, from the cabin: the hatch hangs in what is left of the opening.
        Assert.Empty(Answers(pilot, () => Column(y => Build(server, middle, y))));

        Assert.Equal((0, middle - 1), HangingHatch(server));
        Assert.Equal((0, middle - 1), Hatch(server));
        if (ship == Drone)
        {
            Assert.True(CabinSealed(server));
        }
        else
        {
            // Two openings now: the smaller one on the other side has to be closed.
            Assert.False(CabinSealed(server));
            Column(y => Build(server, middle + 1, y));
            Assert.True(CabinSealed(server));
        }

        AssertInAndOut(server, pilot);
        Assert.Equal((0, middle - 1), HangingHatch(server));
    }

    [Theory]
    [InlineData(Starter)]
    [InlineData(Drone)]
    public void AWalledUpDoorway_HasNoHatch_AndSaysSo_AndItComesBackWithTheOpening(string ship)
    {
        var (server, pilot) = Landed(ship);
        var design = Hatch(server)!.Value;
        GoInside(server, pilot);

        var answers = Answers(pilot, () =>
        {
            for (int x = design.First; x <= design.Last; x++)
            {
                Column(y => Build(server, x, y));
            }
        });

        Assert.Equal(new[] { "@srv.ship.hatch_gone" }, answers);
        Assert.Null(HangingHatch(server));
        Assert.Null(Hatch(server));
        Assert.True(CabinSealed(server)); // a closed wall
        AssertInAndOut(server, pilot);
        Assert.Empty(SentHatchColumns());

        // Landed, from the cabin: what was built into the doorway comes out again, and the hatch hangs in it.
        Assert.Null(HangingHatch(server));
        for (int x = design.First; x <= design.Last; x++)
        {
            Column(y => Mine(server, x, y));
        }

        Assert.Equal(design, HangingHatch(server));
        Assert.Equal(design, Hatch(server));
        Assert.True(CabinSealed(server));
    }

    [Theory]
    [InlineData(Starter)]
    [InlineData(Drone)]
    public void WithNoWallLeftAroundIt_TheHatchGoes_AndOneBlockBringsItBack(string ship)
    {
        var (server, pilot) = Landed(ship);
        int middle = HatchX(server);
        GoInside(server, pilot);
        GoOutside(server, pilot);

        for (int y = 5; y >= 1; y--)
        {
            for (int x = -5; x <= (middle * 2) + 5; x++)
            {
                Mine(server, x, y);
            }
        }

        Assert.Null(Hatch(server));
        Assert.Empty(SentHatchColumns());
        AssertInAndOut(server, pilot);

        GoInside(server, pilot);
        GoOutside(server, pilot);
        Build(server, middle + 1, 1);
        var hatch = Hatch(server);
        Assert.NotNull(hatch);
        Assert.Equal(middle, hatch!.Value.Last);
        Assert.Contains(middle, SentHatchColumns());
    }

    [Theory]
    [InlineData(Starter)]
    [InlineData(Drone)]
    public void ShotJambs_AndTheirRepair_AreFollowedToo(string ship)
    {
        var (server, pilot) = Landed(ship);
        var design = Hatch(server)!.Value;
        string store = ship == Starter ? Ship : Ship + "#" + server.ActiveShipId; // where this ship keeps its cell edits

        // Damage as a hit leaves it: hull cells stored as air, without the owner's mark.
        Column(y => _repo!.SetStructureBlock(store, new Vector3i(0, y, 0), 0));
        GoInside(server, pilot);
        Assert.Equal((0, design.Last), HangingHatch(server));
        Assert.True(CabinSealed(server));

        Column(y => Assert.True(server.RepairShipForTest("Pilot", new RepairShipIntent { Mode = "cell", X = 0, Y = y, Z = 0 })));

        Assert.Equal(design, HangingHatch(server));
        Assert.Equal(design, Hatch(server)); // stored on this ship, not on the player's first one
        Assert.True(CabinSealed(server));
    }

    [Theory]
    [InlineData(Starter)]
    [InlineData(Drone)]
    public void OnlyAWallClosesTheDoorway_ALampOrASecondDoorStaysOut(string ship)
    {
        var (server, pilot) = Landed(ship);
        var design = Hatch(server)!.Value;
        GoInside(server, pilot);

        Assert.Equal(new[] { "@srv.place.door_here" }, Answers(pilot, () => Build(server, design.First, 1, item: "door_slide")));
        Assert.Equal(new[] { "@srv.place.door_here" }, Answers(pilot, () => Build(server, design.First, 1, item: "torch")));
        Assert.Equal(design, HangingHatch(server));

        // A slab is made of an airtight block, but it does not fill its cell.
        string slab = ItemKey.Compose("iron_wall", 0, 0, (int)BlockShape.Slab);
        Assert.Equal(new[] { "@srv.place.door_here" }, Answers(pilot, () => Build(server, design.First, 1, item: slab)));
        Assert.Equal(design, HangingHatch(server));
    }

    [Theory]
    [InlineData(Starter)]
    [InlineData(Drone)]
    public void WhereTheHullWasCutOut_OnlyAWallGoesInToo(string ship)
    {
        var (server, pilot) = Landed(ship);
        var design = Hatch(server)!.Value;
        GoInside(server, pilot);
        GoOutside(server, pilot);
        Column(y => Mine(server, 0, y));
        Assert.Equal(new[] { "@srv.place.door_here" }, Answers(pilot, () => Build(server, 0, 1, item: "torch")));
        GoInside(server, pilot);

        string slab = ItemKey.Compose("iron_wall", 0, 0, (int)BlockShape.Slab);
        foreach (string item in new[] { "torch", slab })
        {
            Column(y => Assert.Equal(new[] { "@srv.place.door_here" }, Answers(pilot, () => Build(server, 0, y, item: item))));
        }

        Assert.Equal((0, design.Last), HangingHatch(server));
        Assert.True(CabinSealed(server));

        Assert.Empty(Answers(pilot, () => Column(y => Build(server, 0, y))));
        Assert.Equal(design, HangingHatch(server));
        Assert.True(CabinSealed(server));
    }

    [Fact]
    public void ABlockTheDesignHasBesideTheHatch_GoesBackIn_EvenWhenItDoesNotSeal()
    {
        BlockDefinition iron = TestContent.Shared.GetBlock("iron_wall")!, torch = TestContent.Shared.GetBlock("torch")!;
        int slab = ShapeCode.Pack((int)BlockShape.Slab, 0);

        // A wall along X with the door at x = 2; its cell at x = 1 was cut out. "beside" is what the design has there.
        string? Refusal(BlockDefinition beside, int besideShape, BlockDefinition block, int shape)
        {
            SpaceStructure Wall(bool cut)
            {
                var s = new SpaceStructure { Id = Ship, Kind = "ship", Width = 5, Height = 4, Length = 5 };
                foreach (int x in new[] { 0, 1, 3, 4 })
                {
                    var (cell, own) = (new Vector3i(x, 1, 0), x == 1);
                    s.Baseline.Add(cell);
                    if (!cut || !own)
                    {
                        s.Set(cell, own ? beside.NumericId : iron.NumericId, 0, 0, own ? besideShape : 0);
                    }
                }

                s.DoorCells.Add(new Vector3i(2, 1, 0));
                return s;
            }

            return ShipExtensionGeometry.ShipDoorwayRefusal(Wall(cut: true), new Vector3i(1, 1, 0), selfBuilt: false, block, shape, () => Wall(cut: false));
        }

        const string Refused = "@srv.place.door_here";
        Assert.Equal(Refused, Refusal(iron, 0, torch, 0));
        Assert.Equal(Refused, Refusal(iron, 0, iron, slab));
        Assert.Null(Refusal(iron, 0, iron, 0));
        Assert.Null(Refusal(torch, 0, torch, 0));
        Assert.Equal(Refused, Refusal(torch, 0, iron, slab));
        Assert.Null(Refusal(torch, 0, iron, 0));
        Assert.Null(Refusal(iron, slab, iron, slab));
    }

    // ---------------- Taking the hatch out ----------------

    [Theory]
    [InlineData(Starter)]
    [InlineData(Drone)]
    public void TheHatchComesOut_AndStaysOut_ThroughFlight_Landing_ShipChangeAndRestart(string ship)
    {
        var (server, pilot) = Landed(ship);
        string id = server.ActiveShipId;
        var design = Hatch(server)!.Value;

        TakeOut(server, pilot);
        Assert.False(CabinSealed(server)); // an open doorway

        AssertInAndOut(server, pilot);
        Assert.Empty(SentHatchColumns());
        Assert.Null(HangingHatch(server));

        // Another ship has its own hatch, and coming back to this one does not bring it back.
        string other = server.FlyShipForTest("Pilot", "hauler");
        Assert.NotNull(HangingHatch(server));
        Assert.True(server.SwitchShip(id));
        Assert.Null(HangingHatch(server));
        Assert.True(server.SwitchShip(other));
        Assert.NotNull(HangingHatch(server));
        Assert.True(server.SwitchShip(id));

        // A block in the doorway and out again is no new hatch either.
        var (origin, _) = server.LandedShipBoundsForTest("Pilot");
        pilot.State.Position = Centre(origin, HatchX(server), 1, 1);
        Assert.Empty(Answers(pilot, () => Build(server, design.First, 1)));
        Mine(server, design.First, 1);
        Assert.Null(HangingHatch(server));

        server.SaveAllForTest();
        server = Started();
        pilot = server.AddLocalPlayer("Pilot");
        Assert.Equal(id, server.ActiveShipId);
        Assert.Null(HangingHatch(server));
        Assert.Null(Hatch(server));
        AssertInAndOut(server, pilot);
    }

    [Theory]
    [InlineData(Starter)]
    [InlineData(Drone)]
    public void TakenOutInTheCabin_AnEnergyDoorHangsTheWholeHatchAgain(string ship)
    {
        var (server, pilot) = Landed(ship);
        var design = Hatch(server)!.Value;
        GoInside(server, pilot);
        TakeOut(server, pilot);
        Assert.False(CabinSealed(server));

        Assert.Empty(Answers(pilot, () => Build(server, design.Last, 1, item: "door_energy")));

        Assert.Equal(design, HangingHatch(server));
        Assert.Equal(design, Hatch(server));
        Assert.True(CabinSealed(server));

        // And it can be taken out again.
        TakeOut(server, pilot);
    }

    [Theory]
    [InlineData(Starter)]
    [InlineData(Drone)]
    public void TheHatchOut_TheWallClosed_ANewDoorHangsInTheSideWall_AndTheShipIsTight(string ship)
    {
        var (server, pilot) = Landed(ship);
        var design = Hatch(server)!.Value;
        GoInside(server, pilot);
        TakeOut(server, pilot);
        for (int x = design.First; x <= design.Last; x++)
        {
            Column(y => Build(server, x, y));
        }

        Assert.True(CabinSealed(server));

        // Cut a doorway into the side wall from outside; it leaks until a door hangs in it.
        GoOutside(server, pilot);
        Column(y => Mine(server, 0, y, 2));
        GoInside(server, pilot);
        Assert.False(CabinSealed(server));
        Assert.Empty(Answers(pilot, () => Build(server, 0, 1, 2, "door_slide")));
        Assert.True(CabinSealed(server));

        AssertInAndOut(server, pilot);
        var s = server.BuildShipStructureForTest("Pilot");
        Assert.Equal(new Vector3i(0, 1, 2), Assert.Single(s.PlacedDoorAxes.Keys));
        Assert.Null(Hatch(server));
        Assert.Null(HangingHatch(server));
    }

    [Fact]
    public void ASlideDoorInTheOpenDoorway_IsOneCellWide_AndTheHatchStaysOut()
    {
        var (server, pilot) = Landed(Starter);
        var design = Hatch(server)!.Value;
        GoInside(server, pilot);
        TakeOut(server, pilot);

        Assert.Empty(Answers(pilot, () => Build(server, design.First, 1, item: "door_slide")));
        Assert.Equal(1f, Assert.Single(server.DoorFits, d => d.Kind == "slide").Width);
        Assert.Null(HangingHatch(server));

        // One of three columns is closed: the ship is tight when the other two are.
        Assert.False(CabinSealed(server));
        Column(y => Build(server, design.First + 1, y));
        Column(y => Build(server, design.Last, y));
        Assert.True(CabinSealed(server));
    }

    [Fact]
    public void AButtonStillHeldOnTheLastBlockOfTheDoorway_DoesNotTakeTheHatchOutThatComesBack()
    {
        var (server, pilot) = Landed(Drone);
        GoInside(server, pilot);
        int x = HatchX(server);
        Column(y => Build(server, x, y));
        Assert.Null(HangingHatch(server));
        Column(y => Mine(server, x, y));
        Assert.NotNull(HangingHatch(server));

        Assert.Empty(Answers(pilot, () => WorldMine(server, pilot, AimedHatch(server))));
        Assert.NotNull(HangingHatch(server));

        TakeOut(server, pilot); // a moment later it comes out
    }

    [Fact]
    public void AFullBackpack_KeepsTheHatchInTheShip()
    {
        var (server, pilot) = Landed(Starter);
        server.Tick(0.6);
        server.Tick(0.6);
        var (origin, _) = server.LandedShipBoundsForTest("Pilot");
        pilot.State.Position = Centre(origin, HatchX(server), 1, -2);
        pilot.State.AboardShip = false; // no cargo hold to take what the pockets cannot
        pilot.State.Inventory.Add("stone", 100_000, 64);

        Assert.Equal(new[] { "@inventory_full" }, Answers(pilot, () => WorldMine(server, pilot, AimedHatch(server))));

        Assert.NotNull(HangingHatch(server));
        Assert.NotNull(Hatch(server));
        Assert.Equal(0, pilot.State.Inventory.CountOf("door_energy"));
    }

    [Fact]
    public void SomebodyElsesHatch_Stays()
    {
        var (server, pilot) = Landed(Drone);
        var guest = server.AddLocalPlayer("Guest");
        server.Tick(0.6);
        server.Tick(0.6);
        var (origin, _) = server.LandedShipBoundsForTest("Pilot");
        guest.State.Position = Centre(origin, HatchX(server), 1, -2);

        Assert.Equal(new[] { "@srv.protect.ship_door" }, Answers(guest, () => WorldMine(server, guest, AimedHatch(server))));

        Assert.Equal(0, guest.State.Inventory.CountOf("door_energy"));
        Assert.NotNull(HangingHatch(server));
        Assert.NotNull(pilot);
    }

    [Theory]
    [InlineData(Starter)]
    [InlineData(Drone)]
    public void OnASpacewalk_TheHatchIsNotTakenOut_TheAnswerSaysWhere(string ship)
    {
        var (server, pilot) = Landed(ship);
        var design = Hatch(server)!.Value;
        GoInside(server, pilot);
        GoOutside(server, pilot);

        Assert.Equal(new[] { "@srv.structure.door_from_inside" }, Answers(pilot, () => Mine(server, design.First, 1)));
        Assert.Equal(design, Hatch(server));
    }

    [Theory]
    [InlineData(Starter)]
    [InlineData(Drone)]
    public void ARoomBehindTheHatch_BreathesOnlyWhileEverythingIsClosed(string ship)
    {
        // The hatch is out, and a room is built around the open doorway: room and cabin are one space, which is tight as
        // long as the room is.
        var (server, pilot) = Landed(ship);
        GoInside(server, pilot);
        var (_, size) = server.LandedShipBoundsForTest("Pilot");
        ShipExtensionTests.BuildRoomBehindTheHatch(server, size.X, size.Y - 1, HatchX(server));
        Assert.True(server.ShipCellSealedForTest("Pilot", HatchX(server), 1, -3));
        TakeOut(server, pilot);
        Assert.True(server.ShipCellSealedForTest("Pilot", HatchX(server), 1, -3));

        Mine(server, HatchX(server), 2, -5); // a hole in the room's back wall
        Assert.False(server.ShipCellSealedForTest("Pilot", HatchX(server), 1, -3));
        Assert.False(CabinSealed(server));

        // With the hatch back the cabin is a space of its own again.
        Build(server, HatchX(server), 1, 0, "door_energy");
        Assert.False(server.ShipCellSealedForTest("Pilot", HatchX(server), 1, -3));
        Assert.True(CabinSealed(server));
    }
}
