// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Localization;
using BlocksBeyondTheStars.Shared.Primitives;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>The starter ship is a real, indestructible structure on the planet (M23a).</summary>
public sealed class ShipStructureTests : IDisposable
{
    private readonly string _root;
    private readonly GameContent _content;

    public ShipStructureTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "bbts_ship_" + Guid.NewGuid().ToString("N"));
        _content = TestContent.Shared;
    }

    private SvGameServer Started(bool placeShip, out SqliteWorldRepository repo)
    {
        repo = new SqliteWorldRepository(new SaveGamePaths(_root, placeShip ? "withship" : "noship"));
        var st = new LoopbackServerTransport(new LoopbackLink());
        var config = new ServerConfig { WorldName = placeShip ? "withship" : "noship", Seed = 1, AutoSaveIntervalMinutes = 9999, PlaceStarterShip = placeShip };
        var server = new SvGameServer(config, _content, st, repo);
        server.Start();
        server.AddLocalPlayer("Host"); // ships are per-player now — a player must exist for one to be stamped
        return server;
    }

    /// <summary>The pad's ground under the middle of the ship, which stands on its legs one block over it (#4797).</summary>
    private static BlocksBeyondTheStars.Shared.Geometry.Vector3i GroundUnderShip(SvGameServer server)
        => server.ShipAnchorBlock is var a ? new(a.X, a.Y - BlocksBeyondTheStars.Shared.Flight.LandingSpotRules.StrutClearance, a.Z) : default;

    [Fact]
    public void ShipHull_IsStamped_AndSolid()
    {
        var server = Started(placeShip: true, out var repo);
        using (repo)
        {
            var a = GroundUnderShip(server);
            // The ground under the ship is solid and protected.
            Assert.False(server.World.GetBlock(a).IsAir);
            Assert.True(server.IsProtectedShipBlock(a.X, a.Y, a.Z));
        }
    }

    [Fact]
    public void LandingPad_TerrainIsFlattenedAndClear()
    {
        // Ship-as-object: pad terrain is levelled by WORLDGEN (FlattenLandingPads) — flat solid ground at
        // the pad height, nothing (terrain bumps, trees, flora) above it — so the placed ship object always
        // sits on clear, level ground. Replaces the old per-landing keep-out/terrain mutation (B31).
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "padflat"));
        using (repo)
        {
            var st = new LoopbackServerTransport(new LoopbackLink());
            var config = new ServerConfig
            {
                WorldName = "padflat",
                Seed = 1,
                StartPlanet = "jungle",
                AutoSaveIntervalMinutes = 9999,
                PlaceStarterShip = true,
            };
            var server = new SvGameServer(config, _content, st, repo);
            server.Start();
            server.AddLocalPlayer("Host");

            var a = GroundUnderShip(server); // (pad centre, pad surface height, pad centre)
            foreach (var (dx, dz) in new[] { (0, 0), (-4, 0), (4, 0), (0, -4), (0, 4), (3, 3), (-3, -3) })
            {
                int x = a.X + dx, z = a.Z + dz;
                Assert.False(server.World.GetBlock(new BlocksBeyondTheStars.Shared.Geometry.Vector3i(x, a.Y, z)).IsAir,
                    $"the pad surface at ({dx},{dz}) must be solid, level ground");
                for (int dy = 1; dy <= 6; dy++)
                {
                    Assert.True(server.World.GetBlock(new BlocksBeyondTheStars.Shared.Geometry.Vector3i(x, a.Y + dy, z)).IsAir,
                        $"the air above the pad at ({dx},{dz}) +{dy} must be clear of terrain/trees");
                }
            }
        }
    }

    [Fact]
    public void Ship_LandsOnDryLand_NotInWater()
    {
        // B36: on a watery world (seas + scattered upland ponds) the landing search must put the ship on DRY
        // land, never in a pond/lake. Jungle has both water and dry ground, so the chosen pad should be dry.
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "wet_world"));
        using (repo)
        {
            var st = new LoopbackServerTransport(new LoopbackLink());
            var config = new ServerConfig
            {
                WorldName = "wet_world",
                Seed = 1,
                StartPlanet = "jungle",
                AutoSaveIntervalMinutes = 9999,
                PlaceStarterShip = true,
            };
            var server = new SvGameServer(config, _content, st, repo);
            server.Start();
            server.AddLocalPlayer("Host");

            Assert.True(server.LandingPadIsDry(0),
                "the ship's landing pad must sit on dry land, never in a sea or upland pond (B36)");
        }
    }

    [Fact]
    public void ShipInterior_IsHollow_NoTerrainIntrusion()
    {
        var server = Started(placeShip: true, out var repo);
        using (repo)
        {
            var a = GroundUnderShip(server);

            // The room over the ground at the ship centre is air (no terrain/flora
            // intruding through the hull), while the ground below stays solid.
            Assert.True(server.World.GetBlock(new BlocksBeyondTheStars.Shared.Geometry.Vector3i(a.X, a.Y + 1, a.Z)).IsAir);
            Assert.False(server.World.GetBlock(a).IsAir);
        }
    }

    [Fact]
    public void ShipHatchDoor_SitsAtCabinFloor_NotOnTheRoof()
    {
        var server = Started(placeShip: true, out var repo);
        using (repo)
        {
            var a = server.ShipAnchorBlock; // (cx, right under the hull, cz) — the ship stands on its legs over the pad (#4797)
            // The ship's hatch door (the energy door nearest the ship anchor) must sit at cabin-floor level —
            // the doorway base is two above the anchor under the hull's floor —
            // never up at the hull roof (B27).
            var hatch = server.DoorSnapshots
                .Where(d => (d.Kind == "energy" || d.Kind == "slide")
                            && System.Math.Abs(d.Pos.X - a.X) < 6f && System.Math.Abs(d.Pos.Z - a.Z) < 8f)
                .OrderBy(d => System.Math.Abs(d.Pos.X - a.X) + System.Math.Abs(d.Pos.Z - a.Z))
                .FirstOrDefault();

            Assert.NotEqual(0, hatch.Id); // a ship hatch door exists
            Assert.InRange(hatch.Pos.Y - a.Y, 1.5f, 2.5f); // ~cabin-floor level, not the roof
        }
    }

    [Fact]
    public void ShipHatch_IsAnEnergyDoor_CentredOnTheHull()
    {
        // Item 35: the box ship's outer hatch is an energy door, and its 3-wide opening is centred on the hull
        // (cx+0.5), not half a block off-centre like the old 2-wide gap.
        var server = Started(placeShip: true, out var repo);
        using (repo)
        {
            var a = server.ShipAnchorBlock;
            var hatch = server.DoorSnapshots
                .Where(d => System.Math.Abs(d.Pos.X - a.X) < 6f && System.Math.Abs(d.Pos.Z - a.Z) < 8f)
                .OrderBy(d => System.Math.Abs(d.Pos.Z - a.Z))
                .FirstOrDefault();

            Assert.NotEqual(0, hatch.Id);
            Assert.Equal("energy", hatch.Kind);                         // the hatch is an energy door
            Assert.InRange(hatch.Pos.X - a.X, 0.25f, 0.75f);            // centred on the hull (cx+0.5), not cx-0.5
        }
    }

    [Fact]
    public void TwoPlayers_GetSeparateShips_AtDistinctStartPoints()
    {
        var server = Started(placeShip: true, out var repo);
        using (repo)
        {
            // 'Host' was added by the helper; add a second player on the same planet.
            server.AddLocalPlayer("Mate");

            var hostAnchor = server.ShipAnchorOf("Host");
            var mateAnchor = server.ShipAnchorOf("Mate");

            // Each player's ship is stamped at its own anchor — they don't share a start point.
            Assert.NotEqual(default, hostAnchor);
            Assert.NotEqual(default, mateAnchor);
            Assert.NotEqual(hostAnchor, mateAnchor);

            // Both ships are mining-protected (each player's hull, not just the last-stamped one).
            Assert.True(server.IsProtectedShipBlock(hostAnchor.X, hostAnchor.Y, hostAnchor.Z));
            Assert.True(server.IsProtectedShipBlock(mateAnchor.X, mateAnchor.Y, mateAnchor.Z));
        }
    }

    [Fact]
    public void ShipHull_IsMiningProtected()
    {
        var server = Started(placeShip: true, out var repo);
        using (repo)
        {
            var a = GroundUnderShip(server);

            // A player standing inside the ship tries to mine the ground under it.
            var pilot = server.AddLocalPlayer("Pilot");
            pilot.State.Position = new BlocksBeyondTheStars.Shared.Geometry.Vector3f(a.X + 0.5f, a.Y + 3f, a.Z + 0.5f);

            server.MineBlock("Pilot", a.X, a.Y, a.Z);

            Assert.False(server.World.GetBlock(a).IsAir); // the ground survives
        }
    }

    [Fact]
    public void HealTank_HealsPlayer_WhenStandingAtIt()
    {
        var server = Started(placeShip: true, out var repo);
        using (repo)
        {
            var pilot = server.AddLocalPlayer("Pilot");
            var tank = server.StationPosition("medbay")!.Value;
            pilot.State.Position = tank; // standing at the heal-tank
            pilot.State.Health = 40f;
            pilot.State.AboardShip = true;

            server.UseStation("Pilot", "medbay");

            Assert.Equal(100f, pilot.State.Health);
        }
    }

    [Fact]
    public void Station_RejectsWhenTooFar()
    {
        var server = Started(placeShip: true, out var repo);
        using (repo)
        {
            var pilot = server.AddLocalPlayer("Pilot");
            pilot.State.AboardShip = true;
            pilot.State.Health = 40f;
            pilot.State.Position = new BlocksBeyondTheStars.Shared.Geometry.Vector3f(1000, 64, 1000); // far away

            server.UseStation("Pilot", "medbay");

            Assert.Equal(40f, pilot.State.Health); // not healed
        }
    }

    [Fact]
    public void Quarters_SetsRespawnPoint()
    {
        var server = Started(placeShip: true, out var repo);
        using (repo)
        {
            var pilot = server.AddLocalPlayer("Pilot");
            var quarters = server.StationPosition("quarters")!.Value;
            pilot.State.Position = quarters;
            pilot.State.AboardShip = true;

            server.UseStation("Pilot", "quarters");

            Assert.Equal(quarters, pilot.State.RespawnPoint);
        }
    }

    [Fact]
    public void Console_IsHandled_AndUnknownStationsNoLongerFailSilently()
    {
        // Issue #463: 'console' (and the since-retired 'lab', #1074) used to fall off the end of the UseStation
        // switch (silent no-op) and their HUD prompts rendered raw keys. Now the console has a server arm, a
        // default arm catches any unknown id, and the prompt label resolves in both languages.
        var server = Started(placeShip: true, out var repo);
        using (repo)
        {
            var pilot = server.AddLocalPlayer("Pilot");
            pilot.State.AboardShip = true;

            // The parametric box ship carries the console; the phantom lab is gone (research → cockpit, #1074).
            var console = server.StationPosition("console");
            Assert.NotNull(console);
            Assert.Null(server.StationPosition("lab"));

            // None of these may throw or corrupt vitals (the console is informational; 'wibble' hits the
            // default arm instead of vanishing silently).
            pilot.State.Health = 40f;
            pilot.State.Position = console!.Value;
            server.UseStation("Pilot", "console");
            Assert.Equal(40f, pilot.State.Health);

            // Prompt labels resolve in both languages (the raw-key bug half of #463).
            var content = TestContent.Shared;
            var en = content.CreateLocalizer(GameLocale.English);
            var de = content.CreateLocalizer(GameLocale.German);
            foreach (var key in new[] { "ui.station.console" })
            {
                Assert.True(en.Has(key), $"missing '{key}' in en locale");
                Assert.True(de.Has(key), $"missing '{key}' in de locale");
            }
        }
    }

    [Fact]
    public void BoxShip_RearNozzles_AreEngineNozzleBlocks_AndTheShipNeedsNoRepair()
    {
        // #2162: the box (starter) ship's two rear corner nozzles stamped as plain carbon, so the client found no engine
        // and parked its exhaust plume on the rear door. They are the real nozzle block now — and swapping the block
        // must not make an untouched ship look damaged to the repair panel.
        var server = Started(placeShip: true, out var repo);
        using (repo)
        {
            var nozzle = _content.GetBlock("engine_nozzle")!.NumericId!.Value;
            var s = server.BuildShipStructureForTest("Host");

            Assert.Equal(nozzle, s.Get(new Vector3i(0, 1, -1)).Value);
            Assert.Equal(nozzle, s.Get(new Vector3i(s.Width - 1, 1, -1)).Value);
            Assert.Equal(0, server.ShipRepairMissingCellsForTest("Host"));
        }
    }

    [Fact]
    public void ShipStructure_IsSeededFromTheShipDesign()
    {
        // item 20 S1: entering space carries the player's ship as a voxel structure (its own sparse block grid)
        // seeded from the ship design, so the flight view can render it 1:1 instead of the cube model.
        var server = Started(placeShip: true, out var repo);
        using (repo)
        {
            var s = server.BuildShipStructureForTest("Host");

            Assert.NotEmpty(s.Cells);                 // a real hull was produced
            Assert.True(s.Width > 0 && s.Height > 0 && s.Length > 0);
            Assert.Equal("ship", s.Kind);
            Assert.Equal("ship:Host", s.Id);
            // Every stored cell is a real (non-air) block id.
            Assert.All(s.Cells.Values, b => Assert.False(b.IsAir));
        }
    }

    [Fact]
    public void BoxShipHatch_ExitCorridorIsClear_AcrossTheFullDoorwayGap()
    {
        // #211: the box ship's hatch used to jam the walk-out three ways — engine nozzles in the gap (outside),
        // medbay/quarters station blocks behind it (inside), and finally a 2-tall opening: the player capsule
        // is 1.88 m and the grounded step-up sweep (stepOffset 0.6) needs that much headroom on top, so the
        // sweep hit the lintel and only a jump (airborne — no step sweep) got through. The full doorway gap
        // must be clear for THREE rows of height (feet/head/step headroom) at the door plane (dz=0), the two
        // approach rows inside (dz=+1,+2) and the exit row outside (dz=-1). (The hatch faces -Z on every
        // ship — the rear-wall convention RegisterDoors relies on too.)
        var server = Started(placeShip: true, out var repo);
        using (repo)
        {
            var s = server.BuildShipStructureForTest("Host");
            Assert.NotEmpty(s.DoorCells); // the box ship has its rear hatch door

            foreach (var door in s.DoorCells)
            {
                foreach (var gx in DoorwayGapColumns(x => !s.Get(new Vector3i(x, door.Y, door.Z)).IsAir, door.X))
                {
                    foreach (int dz in new[] { -1, 0, 1, 2 })
                    {
                        for (int dy = 0; dy <= 2; dy++)
                        {
                            Assert.True(s.Get(new Vector3i(gx, door.Y + dy, door.Z + dz)).IsAir,
                                $"box ship: doorway corridor blocked, x={gx} dy={dy} dz={dz}");
                        }
                    }
                }
            }
        }
    }

    [Fact]
    public void DesignedShipLayouts_ExitCorridorIsClear_AcrossTheFullDoorwayGap()
    {
        // #211 (and the incomplete #181/#182 fix): authored layouts placed engine blocks directly in front of
        // doorway columns, station marker blocks (cargo/medbay) directly behind them, and capped the doorway
        // at 2 blocks — too low for the 1.88 m player capsule plus the 0.6 grounded step-up sweep. For every
        // ship layout in content, the door's full air gap must be clear for THREE rows of height at the door
        // plane (z), the approach rows inside (z+1, z+2) and the exit row outside (z-1).
        int layoutsChecked = 0;
        foreach (var ship in _content.Ships.Values)
        {
            var layout = _content.GetShipLayout(ship.Layout);
            if (layout is null)
            {
                continue;
            }

            layoutsChecked++;

            // Everything except door/hatch markers stamps as a solid, colliding cell (blocks, stations,
            // glass, lights, engines — see BuildShipStructureFrom).
            var solid = layout.Cells
                .Where(c => c.Id != "door_slide" && c.Id != "door_hinge" && c.Id != "door_energy" && c.Id != "hatch")
                .Select(c => (c.X, c.Y, c.Z))
                .ToHashSet();

            foreach (var door in layout.Cells.Where(c => c.Id == "door_slide" || c.Id == "door_hinge" || c.Id == "door_energy"))
            {
                // Mirror the server's axis choice (RegisterDoors/MakeDoor): the rear-wall (z=0) hatch is
                // forced across X; an interior door of a multi-room layout (hammerhead) resolves its wall
                // axis from the jamb probe. Gap columns run along the wall axis; the walk corridor that must
                // stay clear runs along the other. The stern hatch checks one row outside (open space) and
                // two inside; an interior door is approached from both sides, so both get two rows.
                bool xJamb = solid.Contains((door.X - 1, door.Y, door.Z)) || solid.Contains((door.X + 1, door.Y, door.Z));
                bool zJamb = solid.Contains((door.X, door.Y, door.Z - 1)) || solid.Contains((door.X, door.Y, door.Z + 1));
                bool axisX = door.Z == 0 || (xJamb && !zJamb ? true : (zJamb && !xJamb ? false : xJamb));
                var walkOffsets = door.Z == 0 ? new[] { -1, 0, 1, 2 } : new[] { -2, -1, 0, 1, 2 };

                bool SolidAtGap(int g) => axisX
                    ? solid.Contains((g, door.Y, door.Z))
                    : solid.Contains((door.X, door.Y, g));

                foreach (var g in DoorwayGapColumns(SolidAtGap, axisX ? door.X : door.Z))
                {
                    foreach (int dw in walkOffsets)
                    {
                        for (int dy = 0; dy <= 2; dy++)
                        {
                            var probe = axisX
                                ? (g, door.Y + dy, door.Z + dw)
                                : (door.X + dw, door.Y + dy, g);
                            Assert.False(solid.Contains(probe),
                                $"{ship.Key}: doorway corridor blocked, gap={g} dy={dy} dw={dw} axisX={axisX}");
                        }
                    }
                }
            }
        }

        Assert.True(layoutsChecked >= 7, "expected the scout/corvette/hauler/hammerhead/courier/thunderbolt/deathblock layouts to be checked");
    }

    /// <summary>The X columns of a doorway's contiguous air gap around a door marker, scanned like the
    /// server's <c>MakeDoor</c> probe (up to 3 cells each way along the wall).</summary>
    private static IEnumerable<int> DoorwayGapColumns(Func<int, bool> solidAt, int doorX)
    {
        int lo = doorX, hi = doorX;
        for (int s = 1; s <= 3 && !solidAt(doorX - s); s++) { lo = doorX - s; }
        for (int s = 1; s <= 3 && !solidAt(doorX + s); s++) { hi = doorX + s; }
        for (int x = lo; x <= hi; x++) { yield return x; }
    }

    [Fact]
    public void NoShip_WhenDisabled()
    {
        var server = Started(placeShip: false, out var repo);
        using (repo)
        {
            Assert.False(server.IsProtectedShipBlock(0, 64, 0));
        }
    }

    public void Dispose()
    {
        try
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
        }
        catch { }
    }
}
