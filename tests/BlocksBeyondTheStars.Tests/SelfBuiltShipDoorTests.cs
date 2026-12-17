// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;
using SvSession = BlocksBeyondTheStars.GameServer.PlayerSession;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// A door of a self-built ship comes out again (#4430), and a ship's door that stays says so in the ship's own words
/// (#4431). Until then a door was permanent once it stood in a self-built hull: aiming at it and mining answered
/// "This settlement is protected", the door's cell answered "Nothing to mine there", and a construction site that ever
/// held a door could not be cancelled any more. The tests send what the client sends — a WORLD mine for the cell of the
/// doorway centre — beside the structure edits.
/// </summary>
public sealed class SelfBuiltShipDoorTests : IDisposable
{
    private const string Yard = "shipyard:Pilot";
    private const string Ship = "ship:Pilot";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_shipdoor_" + Guid.NewGuid().ToString("N"));
    private readonly GameContent _content = TestContent.Shared;
    private readonly RecordingTransport _t = new();

    public void Dispose()
    {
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

    /// <summary>A world to build a ship in (no starter ship, the classic terrain the keel column is pinned on) — or,
    /// with <paramref name="starterShip"/>, one where the pilot's authored ship stands parked and may fly.</summary>
    private SvGameServer Started(string name, out SqliteWorldRepository repo, bool starterShip = false)
    {
        repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        var config = new ServerConfig { WorldName = name, Seed = 7, AutoSaveIntervalMinutes = 9999, PlaceStarterShip = starterShip };
        if (starterShip)
        {
            config.StartPlanet = "rocky";
            config.Rules.FreeSpaceFlight = true;
            config.Rules.SpaceNpcEnemies = AlienActivity.Off;
        }
        else
        {
            config.World.TerrainGeneration = 0;
        }

        var server = new SvGameServer(config, _content, _t, repo);
        server.Start();
        return server;
    }

    private static ShipState? Custom(SvSession pilot) => pilot.Ships.Values.SingleOrDefault(s => s.IsCustom);

    /// <summary>The cells of the pilot's self-built hull as "x:y:z" (a cell's look and block left out).</summary>
    private static List<string> Cells(SvSession pilot)
        => (Custom(pilot)?.BuiltCells ?? string.Empty).Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(c => c.Split(':')).Select(c => $"{c[0]}:{c[1]}:{c[2]}").ToList();

    /// <summary>What the server answered a player with while an action ran: the refusals, then the chat lines.</summary>
    private List<string> Answers(SvSession who, Action act)
    {
        int before = _t.Sent.Count;
        act();
        var mine = _t.Sent.Skip(before).Where(s => s.Conn == who.ConnectionId).Select(s => s.Msg).ToList();
        return mine.OfType<ActionRejected>().Select(r => r.Reason).Concat(mine.OfType<ServerMessage>().Select(m => m.Text)).ToList();
    }

    /// <summary>The cell the client names when its aim ray crosses the door nearest to a spot: the floor of the doorway
    /// centre (<c>DoorView.AimDoor</c>) — which is the door's own cell only while the doorway is one cell wide.</summary>
    private static Vector3i AimedDoorCell(SvGameServer server, Vector3f near)
    {
        var door = server.DoorSnapshots
            .OrderBy(d => ((d.Pos.X - near.X) * (d.Pos.X - near.X)) + ((d.Pos.Y - near.Y) * (d.Pos.Y - near.Y)) + ((d.Pos.Z - near.Z) * (d.Pos.Z - near.Z)))
            .First();
        return new Vector3i((int)Math.Floor(door.Pos.X), (int)Math.Floor(door.Pos.Y), (int)Math.Floor(door.Pos.Z));
    }

    private static Vector3f Centre(Vector3i origin, int x, int y, int z) => new(origin.X + x + 0.5f, origin.Y + y, origin.Z + z + 0.5f);

    private static void WorldMine(SvGameServer server, SvSession who, Vector3i cell)
        => server.HandlePayloadForTest(who.ConnectionId, NetCodec.Encode(new MineBlockIntent { X = cell.X, Y = cell.Y, Z = cell.Z }));

    private static void StructureMine(SvGameServer server, string id, int x, int y, int z)
        => server.HandleStructureEditForTest("Pilot", new StructureEditIntent { StructureId = id, X = x, Y = y, Z = z, Mine = true });

    private static void Build(SvGameServer server, string id, int x, int y, int z, string item)
        => server.HandleStructureEditForTest("Pilot", new StructureEditIntent { StructureId = id, X = x, Y = y, Z = z, ItemKey = item });

    /// <summary>The valid hull of <see cref="CustomShipTests.BuildValidHull"/> (its door stands at (1,1,0)), commissioned.
    /// Returns the keel's world cell — the hull's origin.</summary>
    private static Vector3i Commissioned(SvGameServer server, SvSession pilot)
    {
        var core = CustomShipTests.LayKeel(server, pilot);
        var helm = CustomShipTests.BuildValidHull(server);
        pilot.State.Position = Centre(core, helm.X, helm.Y, helm.Z);
        server.CommissionShipForTest("Pilot");
        Assert.True(Custom(pilot)!.Commissioned);
        return core;
    }

    // ---------------- The construction site ----------------

    [Fact]
    public void OnTheSite_AimingAtTheDoorAndMining_TakesItOut_AndHandsTheDoorBack()
    {
        var server = Started("door_site", out var repo);
        using (repo)
        {
            var pilot = server.AddLocalPlayer("Pilot");
            var core = CustomShipTests.LayKeel(server, pilot);
            CustomShipTests.BuildValidHull(server);
            int doors = server.DoorCount;
            int had = pilot.State.Inventory.CountOf("door_slide");

            var answers = Answers(pilot, () => WorldMine(server, pilot, AimedDoorCell(server, Centre(core, 1, 1, 0))));

            Assert.Empty(answers);
            Assert.DoesNotContain("1:1:0", Cells(pilot));
            Assert.Equal(had + 1, pilot.State.Inventory.CountOf("door_slide"));
            Assert.Equal(doors - 1, server.DoorCount);

            // The doorway is an ordinary free cell again: a wall closes it, or a door goes back in.
            Build(server, Yard, 1, 1, 0, "iron_wall");
            Assert.Contains("1:1:0", Cells(pilot));
            Assert.Equal(doors - 1, server.DoorCount);
        }
    }

    [Fact]
    public void OnTheSite_AStructureMineOnTheDoorCell_TakesItOutToo()
    {
        var server = Started("door_site_cell", out var repo);
        using (repo)
        {
            var pilot = server.AddLocalPlayer("Pilot");
            CustomShipTests.LayKeel(server, pilot);
            CustomShipTests.BuildValidHull(server);

            Assert.Empty(Answers(pilot, () => StructureMine(server, Yard, 1, 1, 0)));

            Assert.DoesNotContain("1:1:0", Cells(pilot));
            Assert.Equal(1, pilot.State.Inventory.CountOf("door_slide"));
        }
    }

    [Fact]
    public void ADoorBesideAnOpenWall_IsFoundThroughItsDoorway_NotThroughOneCell()
    {
        // The door is hung over the gap it stands in: with the wall beside it still open, the doorway is several cells
        // wide and its centre — the cell the client names — is not the door's own cell.
        var server = Started("door_site_wide", out var repo);
        using (repo)
        {
            var pilot = server.AddLocalPlayer("Pilot");
            var core = CustomShipTests.LayKeel(server, pilot);
            for (int x = 1; x <= 4; x++)
            {
                Build(server, Yard, x, 0, 0, "iron_wall"); // a floor row along the z = 0 wall
            }

            Build(server, Yard, 0, 1, 0, "iron_wall"); // the left jamb; nothing stands to the right
            Build(server, Yard, 1, 1, 0, "door_slide");
            Assert.Contains("1:1:0", Cells(pilot));

            var aimed = AimedDoorCell(server, Centre(core, 1, 1, 0));
            Assert.NotEqual(new Vector3i(core.X + 1, core.Y + 1, core.Z), aimed);

            Assert.Empty(Answers(pilot, () => WorldMine(server, pilot, aimed)));
            Assert.DoesNotContain("1:1:0", Cells(pilot));
        }
    }

    [Fact]
    public void ASiteThatHeldADoor_CanBeCancelled_AndANewKeelLaid()
    {
        var server = Started("door_site_cancel", out var repo);
        using (repo)
        {
            var pilot = server.AddLocalPlayer("Pilot");
            var core = CustomShipTests.LayKeel(server, pilot);
            Build(server, Yard, 0, 1, 0, "door_slide"); // a door on the keel

            // The keel comes out; the door alone still is the build.
            Assert.Empty(Answers(pilot, () => StructureMine(server, Yard, 0, 0, 0)));
            Assert.NotNull(Custom(pilot));

            // The door is the last block: taking it out cancels the build.
            var answers = Answers(pilot, () => WorldMine(server, pilot, AimedDoorCell(server, Centre(core, 0, 1, 0))));
            Assert.Equal(new[] { "@srv.ship.core_removed" }, answers);
            Assert.Null(Custom(pilot));
            Assert.Null(server.ConstructionBoundsForTest("Pilot"));

            // One site per player: with the old one gone, the next keel goes down.
            server.PlaceShipCoreForTest("Pilot", core.X, core.Y, core.Z);
            Assert.NotNull(Custom(pilot));
        }
    }

    [Fact]
    public void AFullBackpack_KeepsTheDoorInTheHull()
    {
        var server = Started("door_site_full", out var repo);
        using (repo)
        {
            var pilot = server.AddLocalPlayer("Pilot");
            var core = CustomShipTests.LayKeel(server, pilot);
            CustomShipTests.BuildValidHull(server);
            pilot.State.AboardShip = false; // at the yard, on the ground: no cargo hold to take what the pockets cannot
            pilot.State.Inventory.Add("stone", 100_000, 64); // every slot full

            var answers = Answers(pilot, () => WorldMine(server, pilot, AimedDoorCell(server, Centre(core, 1, 1, 0))));

            Assert.Equal(new[] { "@inventory_full" }, answers);
            Assert.Contains("1:1:0", Cells(pilot));
            Assert.Equal(0, pilot.State.Inventory.CountOf("door_slide"));

            // With room for it the door comes out.
            pilot.State.Inventory.Remove("stone", 64);
            Assert.Empty(Answers(pilot, () => WorldMine(server, pilot, AimedDoorCell(server, Centre(core, 1, 1, 0)))));
            Assert.DoesNotContain("1:1:0", Cells(pilot));
            Assert.Equal(1, pilot.State.Inventory.CountOf("door_slide"));
        }
    }

    // ---------------- The commissioned ship ----------------

    [Fact]
    public void OnTheParkedShip_TheDoorComesOut_AndTheShipStaysGroundedUntilADoorIsBack()
    {
        var server = Started("door_parked", out var repo);
        using (repo)
        {
            var pilot = server.AddLocalPlayer("Pilot");
            var core = Commissioned(server, pilot);

            Assert.Empty(Answers(pilot, () => WorldMine(server, pilot, AimedDoorCell(server, Centre(core, 1, 1, 0)))));
            Assert.DoesNotContain("1:1:0", Cells(pilot));
            Assert.Equal(1, pilot.State.Inventory.CountOf("door_slide"));

            // The launch check runs at every start: no door, no flight — and it says what is missing.
            var refused = Answers(pilot, () => server.EnterSpace("Pilot"));
            Assert.False(server.InSpace("Pilot"));
            Assert.Contains("@srv.ship.need_door", refused);

            Build(server, Ship, 1, 1, 0, "door_slide");
            Assert.Contains("1:1:0", Cells(pilot));
            server.EnterSpace("Pilot");
            Assert.True(server.InSpace("Pilot"));
        }
    }

    [Fact]
    public void OnTheParkedShip_AStructureMineOnTheDoorCell_TakesItOutToo()
    {
        var server = Started("door_parked_cell", out var repo);
        using (repo)
        {
            var pilot = server.AddLocalPlayer("Pilot");
            Commissioned(server, pilot);

            Assert.Empty(Answers(pilot, () => StructureMine(server, Ship, 1, 1, 0)));

            Assert.DoesNotContain("1:1:0", Cells(pilot));
            Assert.Equal(1, pilot.State.Inventory.CountOf("door_slide"));
        }
    }

    [Fact]
    public void InsideTheShipInFlight_TheDoorComesOut_AndTheHelmKeepsThePilotAboardUntilItIsBack()
    {
        var server = Started("door_flight", out var repo);
        using (repo)
        {
            var pilot = server.AddLocalPlayer("Pilot");
            Commissioned(server, pilot);
            server.EnterSpace("Pilot");
            server.EnterShipInterior("Pilot");
            Assert.True(server.InShipInterior("Pilot"));
            var (origin, _) = server.LandedShipBoundsForTest("Pilot");
            pilot.State.Position = Centre(origin, 1, 1, 1); // in the cabin, at the door

            Assert.Empty(Answers(pilot, () => WorldMine(server, pilot, AimedDoorCell(server, Centre(origin, 1, 1, 0)))));
            Assert.DoesNotContain("1:1:0", Cells(pilot));

            // #2233: a ship that can no longer fly keeps its pilot aboard.
            server.ExitShipToFlight("Pilot");
            Assert.True(server.InShipInterior("Pilot"));
            Assert.False(server.InSpace("Pilot"));

            Build(server, Ship, 1, 1, 0, "door_slide");
            server.ExitShipToFlight("Pilot");
            Assert.True(server.InSpace("Pilot"));
        }
    }

    [Fact]
    public void OnASpacewalk_TheDoorStays_AndTheAnswerSaysWhereItComesOut()
    {
        var server = Started("door_eva", out var repo);
        using (repo)
        {
            var pilot = server.AddLocalPlayer("Pilot");
            Commissioned(server, pilot);
            server.EnterSpace("Pilot");
            server.EnterShipInterior("Pilot");
            server.StartEvaFromShip("Pilot");
            Assert.True(pilot.State.InEva);

            var answers = Answers(pilot, () => StructureMine(server, Ship, 1, 1, 0));

            Assert.Equal(new[] { "@srv.structure.door_from_inside" }, answers);
            Assert.Contains("1:1:0", Cells(pilot));
        }
    }

    // ---------------- Doors that stay ----------------

    [Fact]
    public void SomebodyElsesShip_KeepsItsDoor_OnTheSiteAndCommissioned()
    {
        var server = Started("door_foreign", out var repo);
        using (repo)
        {
            var pilot = server.AddLocalPlayer("Pilot");
            var guest = server.AddLocalPlayer("Guest");
            var core = CustomShipTests.LayKeel(server, pilot);
            var helm = CustomShipTests.BuildValidHull(server);
            guest.State.Position = Centre(core, 1, 1, -2); // outside, in front of the door
            var aimed = AimedDoorCell(server, Centre(core, 1, 1, 0));

            Assert.Equal(new[] { "@srv.protect.ship_door" }, Answers(guest, () => WorldMine(server, guest, aimed)));
            Assert.Contains("1:1:0", Cells(pilot));

            pilot.State.Position = Centre(core, helm.X, helm.Y, helm.Z);
            server.CommissionShipForTest("Pilot");
            Assert.True(Custom(pilot)!.Commissioned);

            Assert.Equal(new[] { "@srv.protect.ship_door" }, Answers(guest, () => WorldMine(server, guest, aimed)));
            Assert.Contains("1:1:0", Cells(pilot));
            Assert.Equal(0, guest.State.Inventory.CountOf("door_slide"));
        }
    }

    [Fact]
    public void TheHatchOfAnAuthoredShip_Stays_AndAnswersInTheShipsOwnWords()
    {
        var server = Started("door_authored", out var repo, starterShip: true);
        using (repo)
        {
            var pilot = server.AddLocalPlayer("Pilot");
            var (origin, size) = server.LandedShipBoundsForTest("Pilot");
            var hatch = server.DoorFits.Single(d => (int)Math.Floor(d.Pos.Z) == origin.Z && d.Pos.X >= origin.X && d.Pos.X <= origin.X + size.X);
            var cell = new Vector3i((int)Math.Floor(hatch.Pos.X), (int)Math.Floor(hatch.Pos.Y), (int)Math.Floor(hatch.Pos.Z));
            pilot.State.Position = new Vector3f(cell.X + 0.5f, cell.Y, cell.Z + 1.5f);
            int doors = server.DoorCount;

            // #4431: on the player's own ship this used to read "This settlement is protected."
            Assert.Equal(new[] { "@srv.protect.ship_door" }, Answers(pilot, () => WorldMine(server, pilot, cell)));
            Assert.Equal(doors, server.DoorCount);

            // Inside the ship in flight the hull stands left of x = 0, where a mined cell arrives wrapped to the far end
            // of the world: the hatch is found the short way round the seam (it used to be found not at all).
            int hatchX = cell.X - origin.X;
            server.EnterSpace("Pilot");
            server.EnterShipInterior("Pilot");
            var (inside, _) = server.LandedShipBoundsForTest("Pilot");
            Assert.True(inside.X < 0, "the ship interior no longer crosses x = 0 — this case needs another seam");
            pilot.State.Position = Centre(inside, hatchX, 1, 1);
            var aimed = AimedDoorCell(server, Centre(inside, hatchX, 1, 0));
            Assert.Equal(new[] { "@srv.protect.ship_door" }, Answers(pilot, () => WorldMine(server, pilot, aimed)));

            // On a spacewalk the hatch is aimed at as a cell of the hull: the same answer instead of "nothing to mine".
            server.StartEvaFromShip("Pilot");
            Assert.True(pilot.State.InEva);
            Assert.Equal(new[] { "@srv.protect.ship_door" }, Answers(pilot, () => StructureMine(server, Ship, hatchX, 1, 0)));
        }
    }
}
