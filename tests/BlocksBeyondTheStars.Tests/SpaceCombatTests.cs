// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>Free space flight, ship weapons, NPC combat and planet enemies (M19 / `anf_space_flight.md` §6-12).</summary>
public sealed class SpaceCombatTests : IDisposable
{
    private readonly string _root;
    private readonly GameContent _content;

    public SpaceCombatTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "bbts_space_" + Guid.NewGuid().ToString("N"));
        _content = TestContent.Shared;
    }

    private SvGameServer NewServer(string name, Action<GameRules> configure, out SqliteWorldRepository repo)
    {
        repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        var st = new LoopbackServerTransport(new LoopbackLink());
        var config = new ServerConfig { WorldName = name, Seed = 1, AutoSaveIntervalMinutes = 9999, PlaceStarterShip = false };
        configure(config.Rules);
        var server = new SvGameServer(config, _content, st, repo);
        server.Start();
        return server;
    }

    // ---------------- #2284: one engage range, a starter laser that reaches it ----------------

    [Fact]
    public void HostileEngageRange_IsTheSharedConstant()
    {
        // The server's damage aura and the client's drawn shots / "attacking" lock state read one number in Shared.
        Assert.Equal(SpaceCombatRules.EngageRange, SvGameServer.ShipEngageRangeForTest);
        Assert.Equal(70f, SpaceCombatRules.EngageRange);
    }

    [Fact]
    public void StarterLaser_ReachesToWithinTenUnitsOfTheEngageRange()
    {
        // A child shot at from the edge of the aura must only fly a little closer to shoot back — not 25 units (#2284).
        var laser = _content.GetShipModule("ship_laser_basic");
        Assert.NotNull(laser);
        float range = (float)laser!.Stats.GetValueOrDefault("weapon_range", 0.0);
        Assert.Equal(60f, range);
        Assert.True(range >= SpaceCombatRules.EngageRange - 10f, "the starter laser must reach to within 10 units of the hostiles' engage range");
        Assert.True(range < SpaceCombatRules.EngageRange, "the hostiles still open fire first — the laser does not out-range them");
    }

    [Fact]
    public void ClassOneCannons_OutReachTheStarterLaser_StepByStep()
    {
        // Review of #2284: lengthening the laser to 60 left ship_cannon_1 at 50 — the first weapon upgrade LOST reach.
        // Each step up the class-1 ladder must gain reach: laser 60 < ship_cannon_1 65 < laser_cannon_2 70.
        float Range(string key) => (float)_content.GetShipModule(key)!.Stats.GetValueOrDefault("weapon_range", 0.0);
        Assert.Equal(65f, Range("ship_cannon_1"));
        Assert.True(Range("ship_cannon_1") > Range("ship_laser_basic"), "the first cannon must reach further than the starter laser");
        Assert.True(Range("laser_cannon_2") > Range("ship_cannon_1"), "the second cannon must reach further than the first");
    }

    // ---------------- Free flight + instance population ----------------

    [Fact]
    public void EnterSpace_RejectedWhenFreeFlightDisabled()
    {
        var server = NewServer("noflight", r => r.FreeSpaceFlight = false, out var repo);
        using (repo)
        {
            server.AddLocalPlayer("Pilot");
            server.EnterSpace("Pilot");
            Assert.False(server.InSpace("Pilot"));
        }
    }

    [Fact]
    public void EnterSpace_SpawnsAsteroids_ButNoDronesWhenCombatOff()
    {
        var server = NewServer("asteroids", r =>
        {
            r.FreeSpaceFlight = true;
            r.SpaceCombat = SpaceCombatMode.Off;
        }, out var repo);
        using (repo)
        {
            server.AddLocalPlayer("Pilot");
            server.EnterSpace("Pilot");

            Assert.True(server.InSpace("Pilot"));
            var entities = server.SpaceEntitiesFor("Pilot");
            // The classic trio hugs the launch point; any further rocks belong to the belt clusters
            // parked at the system's asteroid bodies (#683 S2), well outside the local field.
            Assert.Equal(3, entities.Count(e => e.Kind == CombatEntityKind.Asteroid
                && (e.Position.X * e.Position.X) + (e.Position.Z * e.Position.Z) <= 60f * 60f));
            Assert.DoesNotContain(entities, e => e.Hostile);
        }
    }

    [Fact]
    public void EnterSpace_ParksMineableClustersAtTheSystemsAsteroidBodies()
    {
        // #683 S2: flying INTO the belt means flying through mineable rocks — every landable asteroid
        // body in the resident system carries its own cluster at its flight-view position.
        var server = NewServer("beltrocks", r =>
        {
            r.FreeSpaceFlight = true;
            r.SpaceCombat = SpaceCombatMode.Off;
        }, out var repo);
        using (repo)
        {
            server.AddLocalPlayer("Pilot");
            var system = server.Galaxy.Systems.First(s => s.Bodies.Any(b => b.Id == server.ActiveLocationId));
            var anchor = system.Bodies.First(b => b.Id == server.ActiveLocationId);
            var fields = system.Bodies.Where(b => b.Kind == CelestialKind.AsteroidField).ToList();
            Assert.NotEmpty(fields); // the home system always rolls asteroid bodies (never Desolate)

            server.EnterSpace("Pilot");
            var rocks = server.SpaceEntitiesFor("Pilot")
                .Where(e => e.Kind == CombatEntityKind.Asteroid).ToList();

            foreach (var f in fields)
            {
                float cx = (f.SystemX - anchor.SystemX) * SystemBodyLayout.FlightViewScale;
                float cz = (f.SystemZ - anchor.SystemZ) * SystemBodyLayout.FlightViewScale;
                int near = rocks.Count(r =>
                {
                    float dx = r.Position.X - cx, dz = r.Position.Z - cz;
                    return (dx * dx) + (dz * dz) <= 40f * 40f;
                });
                Assert.True(near >= 4, $"{f.Id}: only {near} mineable rocks parked at the belt body");
            }
        }
    }

    [Fact]
    public void EnterSpace_AtAnAsteroidBody_SpawnsADenseLocalField()
    {
        // #683 S1: launching FROM an asteroid means the ship starts inside the belt — the local field
        // is dense (9 rocks) instead of the classic trio.
        var server = NewServer("densefield", r =>
        {
            r.FreeSpaceFlight = true;
            r.SpaceCombat = SpaceCombatMode.Off;
        }, out var repo);
        using (repo)
        {
            server.AddLocalPlayer("Pilot");
            server.Ship.Modules.Add("jump_generator");
            var rock = server.Galaxy.AllBodies().First(b =>
                b.Kind == CelestialKind.AsteroidField && !string.IsNullOrEmpty(b.PlanetType));
            server.Travel("Pilot", rock.Id);
            Assert.Equal(rock.Id, server.ActiveLocationId);

            server.EnterSpace("Pilot");
            int local = server.SpaceEntitiesFor("Pilot").Count(e => e.Kind == CombatEntityKind.Asteroid
                && (e.Position.X * e.Position.X) + (e.Position.Z * e.Position.Z) <= 60f * 60f);
            Assert.True(local >= 9, $"launching inside the belt should surround the ship with rocks, got {local}");
        }
    }

    [Fact]
    public void EnterSpace_SpawnsDrones_WhenCombatAndNpcEnabled()
    {
        var server = NewServer("drones", r =>
        {
            r.FreeSpaceFlight = true;
            r.SpaceCombat = SpaceCombatMode.PvE;
            r.SpaceNpcEnemies = AlienActivity.Normal; // -> 2 drones
        }, out var repo);
        using (repo)
        {
            server.AddLocalPlayer("Pilot");
            server.EnterSpace("Pilot");
            Assert.Equal(2, server.SpaceEntitiesFor("Pilot").Count(e => e.Kind == CombatEntityKind.Drone));
        }
    }

    [Fact]
    public void EvaStructureEdit_MinesAndPlacesOnTheShipVoxelGrid()
    {
        // item 20 S2: on an EVA you can mine + place blocks on your own ship's voxel structure.
        var server = NewServer("structedit", r => r.FreeSpaceFlight = true, out var repo);
        using (repo)
        {
            var pilot = server.AddLocalPlayer("Pilot");
            server.EnterSpace("Pilot");
            Assert.True(server.InSpace("Pilot"));

            pilot.State.InEva = true;        // editing is gated to a spacewalk
            pilot.State.InstantBuild = true; // free placement → no inventory needed for the test

            // Find a solid hull cell in the player's ship structure.
            int sx = -1, sy = -1, sz = -1;
            for (int x = 0; x < 24 && sx < 0; x++)
                for (int y = 0; y < 24 && sx < 0; y++)
                    for (int z = 0; z < 24 && sx < 0; z++)
                    {
                        if (server.StructureBlockForTest("Pilot", x, y, z) != 0) { sx = x; sy = y; sz = z; }
                    }

            Assert.True(sx >= 0, "the ship structure should have at least one solid cell");

            // Mine it → the cell becomes air.
            server.HandleStructureEditForTest("Pilot",
                new StructureEditIntent { StructureId = "ship:Pilot", X = sx, Y = sy, Z = sz, Mine = true });
            Assert.Equal(0, server.StructureBlockForTest("Pilot", sx, sy, sz));

            // Place iron_wall back into the now-empty cell → the cell is solid again.
            server.HandleStructureEditForTest("Pilot",
                new StructureEditIntent { StructureId = "ship:Pilot", X = sx, Y = sy, Z = sz, Mine = false, ItemKey = "iron_wall" });
            Assert.NotEqual(0, server.StructureBlockForTest("Pilot", sx, sy, sz));
        }
    }

    [Fact]
    public void StructureEdit_RejectedWhenNotOnEva()
    {
        var server = NewServer("structnoteva", r => r.FreeSpaceFlight = true, out var repo);
        using (repo)
        {
            var pilot = server.AddLocalPlayer("Pilot");
            server.EnterSpace("Pilot");
            pilot.State.InEva = false; // piloting, not floating → can't edit the hull

            int sx = -1, sy = -1, sz = -1;
            for (int x = 0; x < 24 && sx < 0; x++)
                for (int y = 0; y < 24 && sx < 0; y++)
                    for (int z = 0; z < 24 && sx < 0; z++)
                    {
                        if (server.StructureBlockForTest("Pilot", x, y, z) != 0) { sx = x; sy = y; sz = z; }
                    }

            server.HandleStructureEditForTest("Pilot",
                new StructureEditIntent { StructureId = "ship:Pilot", X = sx, Y = sy, Z = sz, Mine = true });
            Assert.NotEqual(0, server.StructureBlockForTest("Pilot", sx, sy, sz)); // unchanged
        }
    }

    [Fact]
    public void EvaMine_TakesOreFromAVoxelAsteroid()
    {
        // item 20 S3 + #685: on an EVA you can mine ore blocks off an asteroid — under the same rules as on a
        // planet, so the titanium core (hardness 7.2) needs a tier-2 drill and several hits.
        var server = NewServer("astmine", r => r.FreeSpaceFlight = true, out var repo);
        using (repo)
        {
            var pilot = server.AddLocalPlayer("Pilot");
            server.EnterSpace("Pilot");
            pilot.State.InEva = true;
            pilot.State.SelectedHotbarSlot = 0;
            pilot.State.Inventory.SetSlot(0, new Shared.State.ItemStack("titanium_drill", 1));

            var ast = server.SpaceEntitiesFor("Pilot").First(e => e.Kind == CombatEntityKind.Asteroid);
            int before = server.StructureBlockCountForTest(ast.Id);

            // Mine the ore core (0,0,0 is solid in the generated rock): 4 power-2 hits crack hardness 7.2.
            for (int hit = 0; hit < 4; hit++)
            {
                server.HandleStructureEditForTest("Pilot",
                    new StructureEditIntent { StructureId = ast.Id, X = 0, Y = 0, Z = 0, Mine = true });
            }

            Assert.True(server.StructureBlockCountForTest(ast.Id) < before, "mining removes an ore block");
            Assert.True(pilot.State.Inventory.CountOf("titanium_ore") >= 1, "mining the core yields titanium ore");
        }
    }

    [Fact]
    public void EvaAsteroidMine_NeedsSeveralHits_AndTheRightDrill()
    {
        // #685: a single click no longer pops an asteroid block. Bare hands and an under-tiered drill are
        // rejected on titanium (MinToolTier 2), and even the right drill needs hardness/power hits.
        var server = NewServer("asthard", r => r.FreeSpaceFlight = true, out var repo);
        using (repo)
        {
            var pilot = server.AddLocalPlayer("Pilot");
            server.EnterSpace("Pilot");
            pilot.State.InEva = true;

            var ast = server.SpaceEntitiesFor("Pilot").First(e => e.Kind == CombatEntityKind.Asteroid);
            int before = server.StructureBlockCountForTest(ast.Id);

            // Bare hands: rejected outright — the core block stays, nothing is banked.
            server.HandleStructureEditForTest("Pilot",
                new StructureEditIntent { StructureId = ast.Id, X = 0, Y = 0, Z = 0, Mine = true });
            Assert.Equal(before, server.StructureBlockCountForTest(ast.Id));
            Assert.Equal(0, pilot.State.Inventory.CountOf("titanium_ore"));

            // A tier-1 drill cannot cut titanium either.
            pilot.State.SelectedHotbarSlot = 0;
            pilot.State.Inventory.SetSlot(0, new Shared.State.ItemStack("basic_drill", 1));
            server.HandleStructureEditForTest("Pilot",
                new StructureEditIntent { StructureId = ast.Id, X = 0, Y = 0, Z = 0, Mine = true });
            Assert.Equal(before, server.StructureBlockCountForTest(ast.Id));

            // The tier-2 drill (power 2) works — titanium holds for 3 hits and falls on the 4th.
            pilot.State.Inventory.SetSlot(0, new Shared.State.ItemStack("titanium_drill", 1));
            for (int hit = 0; hit < 3; hit++)
            {
                server.HandleStructureEditForTest("Pilot",
                    new StructureEditIntent { StructureId = ast.Id, X = 0, Y = 0, Z = 0, Mine = true });
                Assert.Equal(before, server.StructureBlockCountForTest(ast.Id));
            }

            server.HandleStructureEditForTest("Pilot",
                new StructureEditIntent { StructureId = ast.Id, X = 0, Y = 0, Z = 0, Mine = true });
            Assert.Equal(before - 1, server.StructureBlockCountForTest(ast.Id));
            Assert.Equal(1, pilot.State.Inventory.CountOf("titanium_ore"));
        }
    }

    [Fact]
    public void EvaAsteroidMine_RefusedWhenTheDropsWouldNotFit()
    {
        // #685 (mirrors #600): while the ore has nowhere to go the break is refused — the cell must NOT be
        // cleared and the drop must NOT vanish. Freeing a slot lets the banked progress finish the job.
        var server = NewServer("astfull", r => r.FreeSpaceFlight = true, out var repo);
        using (repo)
        {
            var pilot = server.AddLocalPlayer("Pilot");
            server.EnterSpace("Pilot");
            pilot.State.InEva = true;
            pilot.State.SelectedHotbarSlot = 0;
            pilot.State.Inventory.SetSlot(0, new Shared.State.ItemStack("titanium_drill", 1));

            // Stuff every personal slot + the whole cargo hold with 1-per-stack tools so nothing can fit
            // (the EVA player still counts as aboard, so the pool would otherwise spill into cargo).
            for (int i = 1; i < pilot.State.Inventory.SlotCount; i++)
            {
                pilot.State.Inventory.SetSlot(i, new Shared.State.ItemStack("basic_drill", 1));
            }

            for (int i = 0; i < server.Ship.Cargo.SlotCount; i++)
            {
                server.Ship.Cargo.SetSlot(i, new Shared.State.ItemStack("basic_drill", 1));
            }

            var ast = server.SpaceEntitiesFor("Pilot").First(e => e.Kind == CombatEntityKind.Asteroid);
            int before = server.StructureBlockCountForTest(ast.Id);

            // Enough hits to break titanium twice over — every attempt must refuse, the rock keeps its block.
            for (int hit = 0; hit < 8; hit++)
            {
                server.HandleStructureEditForTest("Pilot",
                    new StructureEditIntent { StructureId = ast.Id, X = 0, Y = 0, Z = 0, Mine = true });
            }

            Assert.Equal(before, server.StructureBlockCountForTest(ast.Id));
            Assert.Equal(0, pilot.State.Inventory.CountOf("titanium_ore"));

            // Make room → the next hit finishes the break, losslessly.
            pilot.State.Inventory.SetSlot(1, null);
            server.HandleStructureEditForTest("Pilot",
                new StructureEditIntent { StructureId = ast.Id, X = 0, Y = 0, Z = 0, Mine = true });
            Assert.Equal(before - 1, server.StructureBlockCountForTest(ast.Id));
            Assert.Equal(1, pilot.State.Inventory.CountOf("titanium_ore"));
        }
    }

    [Fact]
    public void SpaceAsteroids_RollSeededFamiliesAndSizes()
    {
        // #687: the rocks of a field are no longer identical clones. Rock 0 is pinned to the classic
        // metallic r=2 sphere (a guaranteed titanium core — the anchor for progression + the mining tests),
        // the rest roll seeded families/sizes — and the same world always grows the same rocks again.
        ushort titanium = _content.GetBlock("titanium_ore")!.NumericId.Value;

        List<(int Count, ushort Core)> Snapshot(string name, long seed)
        {
            using var repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
            var st = new LoopbackServerTransport(new LoopbackLink());
            var config = new ServerConfig { WorldName = name, Seed = seed, AutoSaveIntervalMinutes = 9999, PlaceStarterShip = false };
            config.Rules.FreeSpaceFlight = true;
            var server = new SvGameServer(config, _content, st, repo);
            server.Start();
            server.AddLocalPlayer("Pilot");
            server.EnterSpace("Pilot");
            return server.SpaceEntitiesFor("Pilot")
                .Where(e => e.Kind == CombatEntityKind.Asteroid
                    // Launch field only — the belt rock clusters (#683 S2) park at the system's other
                    // asteroid bodies, far outside the local field this test pins.
                    && (e.Position.X * e.Position.X) + (e.Position.Z * e.Position.Z) <= 60f * 60f)
                .Select(e => (server.StructureBlockCountForTest(e.Id), server.StructureCellForTest(e.Id, 0, 0, 0)))
                .ToList();
        }

        var first = Snapshot("astroll", 1);
        Assert.Equal(3, first.Count);
        Assert.Equal(33, first[0].Count);            // the pinned classic rock: r=2 sphere …
        Assert.Equal(titanium, first[0].Core);       // … with its titanium core

        // Every rock is a legal sphere size (r = 1 / 2 / 3 → 7 / 33 / 123 cells).
        Assert.All(first, rock => Assert.Contains(rock.Count, new[] { 7, 33, 123 }));

        // The same world rolls the same rocks again (deterministic — restart-safe).
        Assert.Equal(first, Snapshot("astroll", 1));

        // #719: the roll keys on the SAVED world seed, so reloading the same save under a different
        // launch-config seed must not re-roll the rocks.
        Assert.Equal(first, Snapshot("astroll", 999));

        // And across a handful of seeds the rolled rocks are NOT all clones of the classic one.
        var rolled = new List<(int Count, ushort Core)>();
        for (long seed = 2; seed <= 5; seed++)
        {
            rolled.AddRange(Snapshot("astroll" + seed, seed).Skip(1));
        }

        Assert.Contains(rolled, rock => rock.Count != 33 || rock.Core != titanium);
    }

    [Fact]
    public void PlayerStation_Deploys_BuildsOut_AndCommissions()
    {
        // item 20 S4: deploy a station core, build a hull + airlock around it → it commissions (boardable + map).
        var server = NewServer("pstation", r => r.FreeSpaceFlight = true, out var repo);
        using (repo)
        {
            var pilot = server.AddLocalPlayer("Pilot");
            server.EnterSpace("Pilot");
            pilot.State.InEva = true;
            pilot.State.InstantBuild = true; // free build for the test

            server.DeployStationCoreForTest("Pilot");
            var id = server.OwnedStationIdForTest("Pilot");
            Assert.NotNull(id);
            Assert.False(server.StationIsBoardableForTest(id!)); // just a core so far

            // Build a small hull (the core + 11 walls = 12 blocks).
            for (int i = 1; i <= 11; i++)
            {
                server.HandleStructureEditForTest("Pilot",
                    new StructureEditIntent { StructureId = id!, X = i, Y = 0, Z = 0, Mine = false, ItemKey = "iron_wall" });
            }

            Assert.False(server.StationIsBoardableForTest(id!)); // size met, but no airlock yet

            // Add an airlock door → commissioned.
            server.HandleStructureEditForTest("Pilot",
                new StructureEditIntent { StructureId = id!, X = 0, Y = 1, Z = 0, Mine = false, ItemKey = "door_slide" });
            Assert.True(server.StationIsBoardableForTest(id!));
        }
    }

    [Fact]
    public void PlayerStation_Persists_AcrossServerRestart()
    {
        // item 20 S4: a commissioned player station survives a server restart (same save).
        string id;
        {
            var s1 = NewServer("pstation_persist", r => r.FreeSpaceFlight = true, out var repo1);
            using (repo1)
            {
                var pilot = s1.AddLocalPlayer("Pilot");
                s1.EnterSpace("Pilot");
                pilot.State.InEva = true;
                pilot.State.InstantBuild = true;

                s1.DeployStationCoreForTest("Pilot");
                id = s1.OwnedStationIdForTest("Pilot")!;
                for (int i = 1; i <= 11; i++)
                {
                    s1.HandleStructureEditForTest("Pilot",
                        new StructureEditIntent { StructureId = id, X = i, Y = 0, Z = 0, Mine = false, ItemKey = "iron_wall" });
                }

                s1.HandleStructureEditForTest("Pilot",
                    new StructureEditIntent { StructureId = id, X = 0, Y = 1, Z = 0, Mine = false, ItemKey = "door_slide" });
                Assert.True(s1.StationIsBoardableForTest(id));
                repo1.Flush();
            }
        }

        // Reopen the same world in a fresh server — the station is restored as a boardable body.
        var s2 = NewServer("pstation_persist", r => r.FreeSpaceFlight = true, out var repo2);
        using (repo2)
        {
            Assert.True(s2.StationIsBoardableForTest(id));
        }
    }

    [Fact]
    public void ShipHullEdits_Persist_AcrossServerRestart()
    {
        // item 20 S4 durable save: a player's own EVA hull edits (a mined-out cell + a built cell) survive a
        // server restart and re-entry into space (per-cell deltas re-applied on the rebuilt ship baseline).
        int sx = -1, sy = -1, sz = -1;     // a hull cell we mine out
        int ex = -1, ey = -1, ez = -1;     // an empty cell we build into
        {
            var s1 = NewServer("shipedit_persist", r => r.FreeSpaceFlight = true, out var repo1);
            using (repo1)
            {
                var pilot = s1.AddLocalPlayer("Pilot");
                s1.EnterSpace("Pilot");
                pilot.State.InEva = true;
                pilot.State.InstantBuild = true;

                // Find a solid hull cell to mine and an adjacent air cell to build into.
                for (int x = 0; x < 24 && sx < 0; x++)
                    for (int y = 0; y < 24 && sx < 0; y++)
                        for (int z = 0; z < 24 && sx < 0; z++)
                        {
                            if (s1.StructureBlockForTest("Pilot", x, y, z) != 0) { sx = x; sy = y; sz = z; }
                        }

                Assert.True(sx >= 0, "the ship structure should have at least one solid cell");

                // Mine the hull cell → air.
                s1.HandleStructureEditForTest("Pilot",
                    new StructureEditIntent { StructureId = "ship:Pilot", X = sx, Y = sy, Z = sz, Mine = true });
                Assert.Equal(0, s1.StructureBlockForTest("Pilot", sx, sy, sz));

                // Build iron_wall into the now-empty cell (the same cell, proving a place-delta persists too).
                ex = sx; ey = sy; ez = sz;
                s1.HandleStructureEditForTest("Pilot",
                    new StructureEditIntent { StructureId = "ship:Pilot", X = ex, Y = ey, Z = ez, Mine = false, ItemKey = "iron_wall" });
                Assert.NotEqual(0, s1.StructureBlockForTest("Pilot", ex, ey, ez));

                // Now mine it out again so the persisted end-state is AIR (a removed hull cell), the harder case.
                s1.HandleStructureEditForTest("Pilot",
                    new StructureEditIntent { StructureId = "ship:Pilot", X = sx, Y = sy, Z = sz, Mine = true });
                Assert.Equal(0, s1.StructureBlockForTest("Pilot", sx, sy, sz));
                repo1.Flush();
            }
        }

        // Reopen the same world in a fresh server, re-enter space → the rebuilt ship has the mined-out cell.
        var s2 = NewServer("shipedit_persist", r => r.FreeSpaceFlight = true, out var repo2);
        using (repo2)
        {
            s2.AddLocalPlayer("Pilot");
            s2.EnterSpace("Pilot");
            Assert.Equal(0, s2.StructureBlockForTest("Pilot", sx, sy, sz)); // mined-out hull cell stayed gone
        }
    }

    [Fact]
    public void ShipBuiltCell_Persists_AcrossServerRestart()
    {
        // Companion to the mine case: a cell the player BUILT onto the hull (where the baseline was air) is
        // still solid after a restart + re-entry.
        int bx = -1, by = -1, bz = -1;
        {
            var s1 = NewServer("shipbuilt_persist", r => r.FreeSpaceFlight = true, out var repo1);
            using (repo1)
            {
                var pilot = s1.AddLocalPlayer("Pilot");
                s1.EnterSpace("Pilot");
                pilot.State.InEva = true;
                pilot.State.InstantBuild = true;

                // Find an air cell adjacent to a solid hull cell (a buildable spot just outside the hull).
                for (int x = 0; x < 24 && bx < 0; x++)
                    for (int y = 0; y < 24 && bx < 0; y++)
                        for (int z = 0; z < 24 && bx < 0; z++)
                        {
                            if (s1.StructureBlockForTest("Pilot", x, y, z) != 0
                                && s1.StructureBlockForTest("Pilot", x, y + 1, z) == 0)
                            {
                                bx = x; by = y + 1; bz = z;
                            }
                        }

                Assert.True(bx >= 0, "expected an empty cell above a hull cell");
                s1.HandleStructureEditForTest("Pilot",
                    new StructureEditIntent { StructureId = "ship:Pilot", X = bx, Y = by, Z = bz, Mine = false, ItemKey = "iron_wall" });
                Assert.NotEqual(0, s1.StructureBlockForTest("Pilot", bx, by, bz));
                repo1.Flush();
            }
        }

        var s2 = NewServer("shipbuilt_persist", r => r.FreeSpaceFlight = true, out var repo2);
        using (repo2)
        {
            s2.AddLocalPlayer("Pilot");
            s2.EnterSpace("Pilot");
            Assert.NotEqual(0, s2.StructureBlockForTest("Pilot", bx, by, bz)); // built cell survived the restart
        }
    }

    [Fact]
    public void StructureEdit_RejectedWhenTooFarFromAsteroid()
    {
        // item 20 S5: a static structure can only be edited from close range (anti-grief).
        var server = NewServer("reach", r => r.FreeSpaceFlight = true, out var repo);
        using (repo)
        {
            var pilot = server.AddLocalPlayer("Pilot");
            server.EnterSpace("Pilot");
            pilot.State.InEva = true;

            var ast = server.SpaceEntitiesFor("Pilot").First(e => e.Kind == CombatEntityKind.Asteroid);
            int before = server.StructureBlockCountForTest(ast.Id);

            server.ShipMove("Pilot", 300f, 0f, 0f); // float far away from the field
            server.HandleStructureEditForTest("Pilot",
                new StructureEditIntent { StructureId = ast.Id, X = 0, Y = 0, Z = 0, Mine = true });

            Assert.Equal(before, server.StructureBlockCountForTest(ast.Id)); // out of range → unchanged
        }
    }

    [Fact]
    public void StructureEdit_CannotEditAnotherPlayersShip()
    {
        // item 20 S5: you can't mine/build on another player's ship.
        var server = NewServer("protect", r => r.FreeSpaceFlight = true, out var repo);
        using (repo)
        {
            server.AddLocalPlayer("Alice");
            var bob = server.AddLocalPlayer("Bob");
            server.EnterSpace("Alice");
            server.EnterSpace("Bob");
            bob.State.InEva = true;

            int sx = -1, sy = -1, sz = -1;
            for (int x = 0; x < 24 && sx < 0; x++)
                for (int y = 0; y < 24 && sx < 0; y++)
                    for (int z = 0; z < 24 && sx < 0; z++)
                    {
                        if (server.StructureBlockForTest("Alice", x, y, z) != 0) { sx = x; sy = y; sz = z; }
                    }

            Assert.True(sx >= 0);
            server.HandleStructureEditForTest("Bob",
                new StructureEditIntent { StructureId = "ship:Alice", X = sx, Y = sy, Z = sz, Mine = true });

            Assert.NotEqual(0, server.StructureBlockForTest("Alice", sx, sy, sz)); // Alice's hull is protected
        }
    }

    // ---------------- Weapons + rule gating ----------------

    [Fact]
    public void AsteroidBreaker_BreaksAsteroidsDown_AndEventuallyYieldsLoot()
    {
        var server = NewServer("breaker", r =>
        {
            r.FreeSpaceFlight = true;
            r.AsteroidDestruction = AsteroidDestructionMode.MiningOnly;
        }, out var repo);
        using (repo)
        {
            var pilot = server.AddLocalPlayer("Pilot");
            server.Ship.Modules.Add("asteroid_breaker");
            server.Ship.Modules.Remove("tractor_beam"); // test the direct-to-inventory loot path (no tractor float)
            server.EnterSpace("Pilot");

            // Keep breaking the nearest asteroid: large -> medium -> small -> mineral drops.
            // The tick lets the weapon's server-enforced cooldown cycle between shots (#694).
            for (int i = 0; i < 16 && pilot.State.Inventory.CountOf("iron_ore") == 0; i++)
            {
                var a = server.SpaceEntitiesFor("Pilot").FirstOrDefault(e => e.Kind == CombatEntityKind.Asteroid);
                if (a is null) break;
                server.FireWeapon("Pilot", "asteroid_breaker", a.Id);
                server.TickForTest(2.0);
            }

            Assert.True(pilot.State.Inventory.CountOf("iron_ore") >= 5, "Breaking asteroids down should eventually drop ore.");
        }
    }

    [Fact]
    public void FireWeapon_RangeChecksTheActingPilotsOwnShip_NotTheLastMover()
    {
        // #994: space instances are shared per body and instance.ShipPosition is last-writer-wins across
        // all pilots. The range check (and aim) must use the ACTING pilot's own pose — with the shared
        // field, a wingman reporting from far away made the gunner's point-blank shot "out of range".
        var server = NewServer("perpilot_range", r =>
        {
            r.FreeSpaceFlight = true;
            r.AsteroidDestruction = AsteroidDestructionMode.MiningOnly;
        }, out var repo);
        using (repo)
        {
            server.AddLocalPlayer("Gunner");
            server.Ship.Modules.Add("asteroid_breaker"); // cursor still points at the just-added Gunner
            server.EnterSpace("Gunner");
            var ast = server.SpaceEntitiesFor("Gunner").First(e => e.Kind == CombatEntityKind.Asteroid);

            server.AddLocalPlayer("Wingman");
            server.EnterSpace("Wingman"); // same body → same instance

            // The gunner parks next to the rock; the wingman reports LAST, from far beyond weapon range.
            server.ShipMove("Gunner", ast.Position.X + 4f, ast.Position.Y, ast.Position.Z);
            server.ShipMove("Wingman", ast.Position.X + 800f, ast.Position.Y, ast.Position.Z + 800f);

            float hullBefore = ast.Hull;
            server.FireWeapon("Gunner", "asteroid_breaker", ast.Id);
            Assert.True(ast.Hull < hullBefore,
                "the shot must range-check against the gunner's own ship, not the last pose that arrived");
        }
    }

    [Fact]
    public void Shoot_CarvesVoxelAsteroid_ThenDestroysIt()
    {
        // item 20 S3: voxel ore asteroids carve down as you shoot them (no splitting), then yield loot + vanish.
        var server = NewServer("carve", r =>
        {
            r.FreeSpaceFlight = true;
            r.AsteroidDestruction = AsteroidDestructionMode.MiningOnly;
        }, out var repo);
        using (repo)
        {
            var pilot = server.AddLocalPlayer("Pilot");
            server.Ship.Modules.Add("asteroid_breaker");
            server.Ship.Modules.Remove("tractor_beam"); // direct-to-inventory loot
            server.EnterSpace("Pilot");

            var ast = server.SpaceEntitiesFor("Pilot").First(e => e.Kind == CombatEntityKind.Asteroid);
            int blocksBefore = server.StructureBlockCountForTest(ast.Id);
            Assert.True(blocksBefore > 0, "a voxel asteroid should start with ore blocks");

            // First hit carves the rock down (fewer blocks) but doesn't destroy it — the laser; the breaker takes a rock
            // this small in one go (#4921).
            server.FireWeapon("Pilot", "ship_laser_basic", ast.Id);
            int blocksAfter = server.StructureBlockCountForTest(ast.Id);
            Assert.True(blocksAfter < blocksBefore, "shooting should carve voxel blocks off the asteroid");

            // Keep firing until it's destroyed → its structure is gone and ore was banked.
            // The tick lets the weapon's server-enforced cooldown cycle between shots (#694).
            for (int i = 0; i < 16 && server.SpaceEntitiesFor("Pilot").Any(e => e.Id == ast.Id); i++)
            {
                server.TickForTest(2.0);
                server.FireWeapon("Pilot", "asteroid_breaker", ast.Id);
            }

            Assert.DoesNotContain(server.SpaceEntitiesFor("Pilot"), e => e.Id == ast.Id); // entity gone
            Assert.Equal(0, server.StructureBlockCountForTest(ast.Id));                   // structure gone
            Assert.True(pilot.State.Inventory.CountOf("iron_ore") >= 5, "a destroyed asteroid yields ore");
        }
    }

    [Fact]
    public void CombatWeapon_RejectedWhenShipWeaponsOff()
    {
        var server = NewServer("weapons_off", r =>
        {
            r.FreeSpaceFlight = true;
            r.SpaceCombat = SpaceCombatMode.PvE;
            r.SpaceNpcEnemies = AlienActivity.Rare; // 1 drone
            r.ShipWeapons = ShipWeaponMode.Off;
        }, out var repo);
        using (repo)
        {
            server.AddLocalPlayer("Pilot");
            server.Ship.Modules.Add("ship_cannon_1");
            server.EnterSpace("Pilot");

            var drone = server.SpaceEntitiesFor("Pilot").First(e => e.Kind == CombatEntityKind.Drone);
            server.FireWeapon("Pilot", "ship_cannon_1", drone.Id);

            Assert.Contains(server.SpaceEntitiesFor("Pilot"), e => e.Id == drone.Id);
            Assert.Equal(drone.HullMax, drone.Hull); // unharmed
        }
    }

    [Fact]
    public void ShipCannon_DestroysDrone_WhenWeaponsAllowed()
    {
        var server = NewServer("cannon", r =>
        {
            r.FreeSpaceFlight = true;
            r.SpaceCombat = SpaceCombatMode.PvE;
            r.SpaceNpcEnemies = AlienActivity.Rare; // 1 drone, hull 40
            r.ShipWeapons = ShipWeaponMode.NpcsOnly;
        }, out var repo);
        using (repo)
        {
            var pilot = server.AddLocalPlayer("Pilot");
            server.Ship.Modules.Add("ship_cannon_1"); // 20 dmg
            server.Ship.Modules.Remove("tractor_beam"); // loot drops straight to inventory (no tractor float)
            server.EnterSpace("Pilot");

            var drone = server.SpaceEntitiesFor("Pilot").First(e => e.Kind == CombatEntityKind.Drone);
            server.ShipMove("Pilot", drone.Position.X, drone.Position.Y, drone.Position.Z); // close to fire (range from ship)
            server.FireWeapon("Pilot", "ship_cannon_1", drone.Id); // 40 -> 20
            server.TickForTest(1.1); // let the cannon's server-enforced cooldown cycle (#694)
            server.FireWeapon("Pilot", "ship_cannon_1", drone.Id); // destroyed

            Assert.DoesNotContain(server.SpaceEntitiesFor("Pilot"), e => e.Id == drone.Id);
            Assert.True(pilot.State.Inventory.CountOf("data_fragment") >= 1);
        }
    }

    [Fact]
    public void StarterShip_HasADualLaser_ThatMinesAsteroids()
    {
        var server = NewServer("laser_mine", r =>
        {
            r.FreeSpaceFlight = true;
            r.AsteroidDestruction = AsteroidDestructionMode.MiningOnly; // a pure cannon couldn't, but the dual laser can
        }, out var repo);
        using (repo)
        {
            server.AddLocalPlayer("Pilot");
            Assert.True(server.Ship.HasModule("ship_laser_basic")); // fitted on every starter ship
            server.EnterSpace("Pilot");

            var ast = server.SpaceEntitiesFor("Pilot").First(e => e.Kind == CombatEntityKind.Asteroid);
            server.ShipMove("Pilot", ast.Position.X, ast.Position.Y, ast.Position.Z); // close enough to fire
            float before = ast.Hull;
            server.FireWeapon("Pilot", "ship_laser_basic", ast.Id);

            Assert.True(ast.Hull < before, "The dual laser should mine asteroids even in MiningOnly mode.");
        }
    }

    [Fact]
    public void StarterShip_DualLaser_AlsoDamagesHostiles()
    {
        var server = NewServer("laser_fight", r =>
        {
            r.FreeSpaceFlight = true;
            r.SpaceCombat = SpaceCombatMode.PvE;
            r.SpaceNpcEnemies = AlienActivity.Rare;
            r.ShipWeapons = ShipWeaponMode.NpcsOnly;
        }, out var repo);
        using (repo)
        {
            server.AddLocalPlayer("Pilot");
            server.EnterSpace("Pilot");

            var drone = server.SpaceEntitiesFor("Pilot").First(e => e.Kind == CombatEntityKind.Drone);
            server.ShipMove("Pilot", drone.Position.X, drone.Position.Y, drone.Position.Z);
            float before = drone.Hull;
            server.FireWeapon("Pilot", "ship_laser_basic", drone.Id);

            Assert.True(drone.Hull < before, "The dual laser should also fight hostiles.");
        }
    }

    [Fact]
    public void StarterKit_IncludesASimpleMeleeWeapon()
    {
        var server = NewServer("kit", r => r.FreeSpaceFlight = true, out var repo);
        using (repo)
        {
            var pilot = server.AddLocalPlayer("Pilot");
            Assert.True(pilot.State.Inventory.CountOf("machete") >= 1, "A new player should start with a melee weapon.");
        }
    }

    // ---------------- Ship defeat = no permanent loss ----------------

    [Fact]
    public void NpcDrones_DisableShip_AndRecoverWithoutPermanentLoss()
    {
        var server = NewServer("defeat", r =>
        {
            r.FreeSpaceFlight = true;
            r.SpaceCombat = SpaceCombatMode.PvE;
            r.SpaceNpcEnemies = AlienActivity.Normal; // 2 drones, 5 dps each = 10/s
        }, out var repo);
        using (repo)
        {
            var pilot = server.AddLocalPlayer("Pilot");
            server.EnterSpace("Pilot");
            Assert.True(server.InSpace("Pilot"));

            // Drones now spawn far from the launch point (safe launch); fly into their midst to be engaged.
            var drone = server.SpaceEntitiesFor("Pilot").First(e => e.Kind == CombatEntityKind.Drone);
            server.ShipMove("Pilot", drone.Position.X, drone.Position.Y, drone.Position.Z);

            // The starter now launches with shields up: 100 hull + 25 design shield + 30 baseline shield = 155
            // effective HP. At 10 dps that's ~16s; tick well past it so the ship is reliably disabled.
            server.Tick(30.0);

            Assert.False(server.InSpace("Pilot"));        // forced out of space
            Assert.Equal(50f, server.Ship.Hull);           // rescued with half its hull (#4427), not a free full repair
            Assert.Equal(100f, pilot.State.Health);         // respawned at heal-tank
            Assert.False(server.Ship.Downed);               // KeepShipOnDeath=true → not grounded
        }
    }

    [Fact]
    public void KeepShipOff_DefeatLeavesWreck_AndGroundsRelaunch()
    {
        // KeepShipOnDeath=false: a ship lost in combat is NOT free-restored — it is downed (hull 0) and grounded
        // until repaired, so a relaunch is rejected.
        var server = NewServer("wreck", r =>
        {
            r.FreeSpaceFlight = true;
            r.SpaceCombat = SpaceCombatMode.PvE;
            r.SpaceNpcEnemies = AlienActivity.Normal; // 2 drones, 10 dps
            r.KeepShipOnDeath = false;
        }, out var repo);
        using (repo)
        {
            server.AddLocalPlayer("Pilot");
            server.EnterSpace("Pilot");
            var drone = server.SpaceEntitiesFor("Pilot").First(e => e.Kind == CombatEntityKind.Drone);
            server.ShipMove("Pilot", drone.Position.X, drone.Position.Y, drone.Position.Z);
            server.Tick(30.0);

            Assert.False(server.InSpace("Pilot")); // forced out of space
            Assert.True(server.Ship.Downed);        // grounded as a wreck
            Assert.Equal(0f, server.Ship.Hull);     // hull NOT restored (the wreck must be repaired)

            // Relaunch is blocked until the wreck is repaired.
            server.EnterSpace("Pilot");
            Assert.False(server.InSpace("Pilot"));
        }
    }

    [Fact]
    public void KeepShipOff_RepairingWreck_RestoresFlight()
    {
        var server = NewServer("wreckrepair", r =>
        {
            r.FreeSpaceFlight = true;
            r.SpaceCombat = SpaceCombatMode.PvE;
            r.SpaceNpcEnemies = AlienActivity.Normal;
            r.KeepShipOnDeath = false;
        }, out var repo);
        using (repo)
        {
            var pilot = server.AddLocalPlayer("Pilot");
            server.EnterSpace("Pilot");
            var drone = server.SpaceEntitiesFor("Pilot").First(e => e.Kind == CombatEntityKind.Drone);
            server.ShipMove("Pilot", drone.Position.X, drone.Position.Y, drone.Position.Z);
            server.Tick(30.0);
            Assert.True(server.Ship.Downed);

            // Repair the wreck for free (creative-style) → hull + carved cells restored, flight ungated.
            pilot.State.InstantBuild = true;
            server.RepairShipForTest("Pilot", new RepairShipIntent { Mode = "all" });

            Assert.False(server.Ship.Downed);
            Assert.True(server.Ship.Hull >= 100f);

            server.EnterSpace("Pilot");
            Assert.True(server.InSpace("Pilot"));
        }
    }

    [Fact]
    public void KeepShipOff_Wreck_SurvivesServerRestart_AndStaysGrounded()
    {
        // #419: ShipState.Downed was not persisted, so a maintenance restart handed the wrecked ship back
        // fully repaired and flight-ready for free. The wreck must survive save → reload.
        var server = NewServer("wreckpersist", r =>
        {
            r.FreeSpaceFlight = true;
            r.SpaceCombat = SpaceCombatMode.PvE;
            r.SpaceNpcEnemies = AlienActivity.Normal;
            r.KeepShipOnDeath = false;
        }, out var repo);
        using (repo)
        {
            server.AddLocalPlayer("Pilot");
            server.EnterSpace("Pilot");
            var drone = server.SpaceEntitiesFor("Pilot").First(e => e.Kind == CombatEntityKind.Drone);
            server.ShipMove("Pilot", drone.Position.X, drone.Position.Y, drone.Position.Z);
            server.Tick(30.0);
            Assert.True(server.Ship.Downed);
            Assert.Equal(0f, server.Ship.Hull);

            server.Stop(); // saves players + ships
        }

        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();

        // Restart on the same save: the ship must come back as a grounded wreck, not flight-ready at full hull.
        var server2 = NewServer("wreckpersist", r =>
        {
            r.FreeSpaceFlight = true;
            r.SpaceCombat = SpaceCombatMode.PvE;
            r.SpaceNpcEnemies = AlienActivity.Normal;
            r.KeepShipOnDeath = false;
        }, out var repo2);
        using (repo2)
        {
            server2.AddLocalPlayer("Pilot");
            Assert.True(server2.Ship.Downed);   // wreck flag survived the reload
            Assert.Equal(0f, server2.Ship.Hull); // hull NOT clamped back to full on load

            server2.EnterSpace("Pilot");
            Assert.False(server2.InSpace("Pilot")); // still grounded until repaired
        }
    }

    // ---------------- Ship module build flow (over the wire) ----------------

    [Fact]
    public void BuildShipModule_ConsumesMaterials_AndRaisesHull()
    {
        using var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "build"));
        var link = new LoopbackLink();
        using var st = new LoopbackServerTransport(link);
        using var client = new LoopbackClientTransport(link);
        var config = new ServerConfig { WorldName = "build", Seed = 1, AutoSaveIntervalMinutes = 9999, PlaceStarterShip = false };

        var server = new SvGameServer(config, _content, st, repo);
        server.Start();
        client.Connect("loopback", 0);
        client.Send(NetCodec.Encode(new JoinRequest { ContentFingerprint = TestJoin.Fingerprint, PlayerName = "Builder" }), DeliveryMode.ReliableOrdered);
        server.Tick(0.1);

        var state = server.Sessions[1].State;
        state.UnlockedBlueprints.Add("hull_plating");
        state.Inventory.Add("titanium_plate", 20, 99);
        state.Inventory.Add("iron_plate", 20, 99);
        state.Inventory.Add("steel", 6, 99); // Task 5 Stage 4: hull plating now also needs steel
        state.Inventory.Add("lead_ingot", 4, 99); // #1107: and lead for the radiation shielding

        client.Send(NetCodec.Encode(new BuildShipModuleIntent { ModuleKey = "hull_plating" }), DeliveryMode.ReliableOrdered);
        server.Tick(0.1);

        Assert.True(server.Ship.HasModule("hull_plating"));
        Assert.Equal(0, state.Inventory.CountOf("titanium_plate"));
        Assert.Equal(0, state.Inventory.CountOf("iron_plate"));
    }

    [Fact]
    public void BuildShipModule_RadarArray_WidensRadarRange()
    {
        using var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "radar"));
        var link = new LoopbackLink();
        using var st = new LoopbackServerTransport(link);
        using var client = new LoopbackClientTransport(link);
        var config = new ServerConfig { WorldName = "radar", Seed = 1, AutoSaveIntervalMinutes = 9999, PlaceStarterShip = false };

        var server = new SvGameServer(config, _content, st, repo);
        server.Start();
        client.Connect("loopback", 0);
        client.Send(NetCodec.Encode(new JoinRequest { ContentFingerprint = TestJoin.Fingerprint, PlayerName = "Builder" }), DeliveryMode.ReliableOrdered);
        server.Tick(0.1);

        float before = server.ShipRadarRange;

        var state = server.Sessions[1].State;
        state.UnlockedBlueprints.Add("radar_array");
        state.Inventory.Add("titanium_plate", 10, 99);
        state.Inventory.Add("cable", 10, 99);
        state.Inventory.Add("glass", 4, 99);
        state.Inventory.Add("energy_cell_1", 3, 99);
        state.Inventory.Add("magnet", 2, 99); // Task 5: radar_array now also needs magnets

        client.Send(NetCodec.Encode(new BuildShipModuleIntent { ModuleKey = "radar_array" }), DeliveryMode.ReliableOrdered);
        server.Tick(0.1);

        Assert.True(server.Ship.HasModule("radar_array"));
        Assert.Equal(before + 170f, server.ShipRadarRange); // radar_bonus stat
    }

    /// <summary>#799: the Mk3 AI core REPLACES an installed Mk2 — the old core leaves the module list
    /// and half its build cost (floor per item) comes back as salvage.</summary>
    [Fact]
    public void BuildShipModule_AiCoreMk3_ReplacesMk2_AndSalvagesHalfItsCost()
    {
        using var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "aicore"));
        var link = new LoopbackLink();
        using var st = new LoopbackServerTransport(link);
        using var client = new LoopbackClientTransport(link);
        var config = new ServerConfig { WorldName = "aicore", Seed = 1, AutoSaveIntervalMinutes = 9999, PlaceStarterShip = false };

        var server = new SvGameServer(config, _content, st, repo);
        server.Start();
        client.Connect("loopback", 0);
        client.Send(NetCodec.Encode(new JoinRequest { ContentFingerprint = TestJoin.Fingerprint, PlayerName = "Builder" }), DeliveryMode.ReliableOrdered);
        server.Tick(0.1);

        // Exactly both build costs: mk2 (4 df, 12 cable, 2 ec, 4 glass) + mk3 (8 df, 12 ti, 6 ec, 20 cable).
        var state = server.Sessions[1].State;
        state.UnlockedBlueprints.Add("ai_core_mk2");
        state.UnlockedBlueprints.Add("ai_core_mk3");
        state.Inventory.Add("data_fragment", 12, 99);
        state.Inventory.Add("cable", 32, 99);
        state.Inventory.Add("energy_cell_1", 8, 99);
        state.Inventory.Add("glass", 4, 99);
        state.Inventory.Add("titanium_plate", 12, 99);

        client.Send(NetCodec.Encode(new BuildShipModuleIntent { ModuleKey = "ai_core_mk2" }), DeliveryMode.ReliableOrdered);
        server.Tick(0.1);
        Assert.True(server.Ship.HasModule("ai_core_mk2"));

        client.Send(NetCodec.Encode(new BuildShipModuleIntent { ModuleKey = "ai_core_mk3" }), DeliveryMode.ReliableOrdered);
        server.Tick(0.1);

        Assert.True(server.Ship.HasModule("ai_core_mk3"));
        Assert.False(server.Ship.HasModule("ai_core_mk2")); // the Mk2 came out of the rack

        // Everything was spent; what's left is exactly the Mk2 salvage at DisassemblyRecoveryRate 0.5.
        Assert.Equal(2, state.Inventory.CountOf("data_fragment"));
        Assert.Equal(6, state.Inventory.CountOf("cable"));
        Assert.Equal(1, state.Inventory.CountOf("energy_cell_1"));
        Assert.Equal(2, state.Inventory.CountOf("glass"));
        Assert.Equal(0, state.Inventory.CountOf("titanium_plate"));
    }

    // ---------------- Collision ----------------

    [Fact]
    public void FlyingIntoAsteroid_DamagesShip()
    {
        var server = NewServer("collide", r => r.FreeSpaceFlight = true, out var repo);
        using (repo)
        {
            server.AddLocalPlayer("Pilot");
            server.EnterSpace("Pilot");
            float before = server.Ship.Hull + server.Ship.Shield; // a ram is absorbed by the shield first

            var ast = server.SpaceEntitiesFor("Pilot").First(e => e.Kind == CombatEntityKind.Asteroid);
            server.ShipMove("Pilot", ast.Position.X, ast.Position.Y, ast.Position.Z); // fly straight into it
            server.Tick(0.1);

            Assert.True(server.Ship.Hull + server.Ship.Shield < before, "Colliding with an asteroid should damage the ship.");
        }
    }

    [Fact]
    public void DriftingInOpenSpace_DoesNotDamageShip()
    {
        var server = NewServer("nocollide", r => r.FreeSpaceFlight = true, out var repo);
        using (repo)
        {
            server.AddLocalPlayer("Pilot");
            server.EnterSpace("Pilot");
            float before = server.Ship.Hull;

            server.Tick(0.1); // ship sits at the origin; asteroids are far away
            Assert.Equal(before, server.Ship.Hull);
        }
    }

    // ---------------- #3420: rams by the rock's real size ----------------

    /// <summary>Where the flight view holds a ship that flies at a rock of radius <paramref name="r"/> along +X: the rock's
    /// blocks reach r + 0.5 from its centre, the ship's centre stays <see cref="SpaceCombatRules.ShipRockRadius"/> further
    /// out (<c>RockKeepOut</c>), plus <paramref name="extra"/>.</summary>
    private static Vector3f SurfacePose(Vector3f rock, int r, float extra = 0f)
        => new(rock.X - (r + 0.5f + SpaceCombatRules.ShipRockRadius + extra), rock.Y, rock.Z);

    private static float Hp(SvGameServer server) => server.Ship.Hull + server.Ship.Shield; // a ram dents the shield first

    private static void FlyTo(SvGameServer server, Vector3f at, double seconds = 0.1)
    {
        server.ShipMove("Pilot", at.X, at.Y, at.Z);
        server.Tick(seconds);
    }

    [Fact]
    public void AFastHitOnABigRock_AtItsSurface_DamagesTheShip()
    {
        var server = NewServer("ram_fast", r => r.FreeSpaceFlight = true, out var repo);
        using (repo)
        {
            server.AddLocalPlayer("Pilot");
            server.EnterSpace("Pilot");
            var rock = new Vector3f(0f, 300f, 0f); // far above the launch field
            server.SpawnAsteroidForTest("Pilot", rock, radius: 3);
            var surface = SurfacePose(rock, 3);
            Assert.True(rock.DistanceSquared(surface) > 3f * 3f, "the old fixed 3-unit centre check never reached this spot");

            FlyTo(server, SurfacePose(rock, 3, extra: 2f)); // closing in, not yet touching…
            float before = Hp(server);
            FlyTo(server, surface);                          // …stopped at the surface: 20 u/s into the rock

            Assert.True(Hp(server) < before, "A fast hit on a big rock's surface should dent the ship.");
        }
    }

    [Fact]
    public void ASlowTouch_AndRestingAtTheRock_DoNotHurt()
    {
        var server = NewServer("ram_slow", r => r.FreeSpaceFlight = true, out var repo);
        using (repo)
        {
            server.AddLocalPlayer("Pilot");
            server.EnterSpace("Pilot");
            var rock = new Vector3f(0f, 300f, 0f);
            server.SpawnAsteroidForTest("Pilot", rock, radius: 3);

            FlyTo(server, SurfacePose(rock, 3, extra: 1f));
            float before = Hp(server);
            for (int i = 4; i >= 0; i--)
            {
                FlyTo(server, SurfacePose(rock, 3, extra: i * 0.2f)); // 0.2 units per 0.1 s: 2 u/s, under the 3 u/s threshold
            }

            for (int i = 0; i < 20; i++)
            {
                FlyTo(server, SurfacePose(rock, 3)); // thrust held into the rock: the flight view keeps reporting the surface
            }

            Assert.True(Hp(server) >= before, "A slow touch and resting at the rock should not hurt the ship.");
        }
    }

    [Fact]
    public void AfterAFastHit_RestingAtTheRock_IsNotRammedAgain()
    {
        var server = NewServer("ram_rest", r => r.FreeSpaceFlight = true, out var repo);
        using (repo)
        {
            server.AddLocalPlayer("Pilot");
            server.EnterSpace("Pilot");
            var rock = new Vector3f(0f, 300f, 0f);
            server.SpawnAsteroidForTest("Pilot", rock, radius: 3);

            FlyTo(server, SurfacePose(rock, 3, extra: 2f));
            float before = Hp(server);
            FlyTo(server, SurfacePose(rock, 3));
            float afterHit = Hp(server);
            Assert.True(afterHit < before, "the fast hit itself dents the ship");

            for (int i = 0; i < 30; i++)
            {
                FlyTo(server, SurfacePose(rock, 3)); // three seconds at the surface — far past the 0.8 s ram cooldown
            }

            // The baseline used to stay at the pre-impact spot while touching, so every cooldown re-read the same hit.
            Assert.True(Hp(server) >= afterHit, "Resting at the rock after a ram should not ram the ship again.");
        }
    }

    [Fact]
    public void APebble_IsTouchedCloserInThanABoulder()
    {
        var server = NewServer("ram_pebble", r => r.FreeSpaceFlight = true, out var repo);
        using (repo)
        {
            server.AddLocalPlayer("Pilot");
            server.EnterSpace("Pilot");
            var pebble = new Vector3f(0f, 300f, 0f);
            server.SpawnAsteroidForTest("Pilot", pebble, radius: 1);

            // A boulder's surface distance is a clear miss for a pebble, however fast…
            FlyTo(server, SurfacePose(pebble, 3, extra: 2f));
            float before = Hp(server);
            FlyTo(server, SurfacePose(pebble, 3));
            Assert.True(Hp(server) >= before, "A boulder's surface distance should be a miss for a pebble.");

            // …while its own surface is a hit.
            FlyTo(server, SurfacePose(pebble, 1, extra: 2f));
            before = Hp(server);
            FlyTo(server, SurfacePose(pebble, 1));
            Assert.True(Hp(server) < before, "A fast hit on a pebble's surface should dent the ship.");
        }
    }

    [Fact]
    public void DistantHostile_DoesNotDamageShip_UntilWithinRange()
    {
        var server = NewServer("engage", r =>
        {
            r.FreeSpaceFlight = true;
            r.SpaceCombat = SpaceCombatMode.PvE;
            r.SpaceNpcEnemies = AlienActivity.Rare; // 1 drone
        }, out var repo);
        using (repo)
        {
            server.AddLocalPlayer("Pilot");
            server.EnterSpace("Pilot");
            var drone = server.SpaceEntitiesFor("Pilot").First(e => e.Kind == CombatEntityKind.Drone);

            // Parked far away, the drone can't touch the ship (no relentless off-screen plinking). Incoming fire
            // is absorbed by the shield first, so compare total effective HP (shield + hull).
            drone.Position = new Vector3f(500f, 0f, 0f);
            float before = server.Ship.Hull + server.Ship.Shield;
            server.Tick(3.0);
            Assert.Equal(before, server.Ship.Hull + server.Ship.Shield);

            // Brought within engagement range, it deals damage as usual.
            drone.Position = new Vector3f(12f, 0f, 0f);
            server.Tick(2.0);
            Assert.True(server.Ship.Hull + server.Ship.Shield < before, "A hostile within engagement range should damage the ship.");
        }
    }

    // ---------------- Tractor beam (salvage) ----------------

    [Fact]
    public void TractorBeam_PullsSalvageDrops_IntoCargo()
    {
        var server = NewServer("tractor", r =>
        {
            r.FreeSpaceFlight = true;
            r.AsteroidDestruction = AsteroidDestructionMode.MiningOnly;
        }, out var repo);
        using (repo)
        {
            server.AddLocalPlayer("Pilot");
            server.Ship.Modules.Add("asteroid_breaker");
            server.Ship.Modules.Add("tractor_beam"); // with a tractor, the smallest chunks float as salvage
            server.EnterSpace("Pilot");

            // Break asteroids down until a floating salvage drop appears. The tick (BEFORE the shot, so a
            // fresh drop is never passively swept up mid-loop) lets the server-enforced cooldown cycle (#694).
            CombatEntity? drop = null;
            for (int i = 0; i < 24 && drop == null; i++)
            {
                server.TickForTest(2.0);
                var a = server.SpaceEntitiesFor("Pilot").FirstOrDefault(e => e.Kind == CombatEntityKind.Asteroid);
                if (a != null)
                {
                    server.FireWeapon("Pilot", "asteroid_breaker", a.Id);
                }

                drop = server.SpaceEntitiesFor("Pilot").FirstOrDefault(e => e.Kind == CombatEntityKind.ResourceDrop);
            }

            Assert.NotNull(drop); // breaking the smallest asteroid left a salvage drop (not instant loot)
            Assert.Equal(0, server.Ship.Cargo.CountOf("iron_ore")); // not collected yet

            // Fly onto the drop; the tractor pulls it into the cargo hold.
            server.ShipMove("Pilot", drop!.Position.X, drop.Position.Y, drop.Position.Z);
            server.Tick(0.1);

            Assert.True(server.Ship.Cargo.CountOf("iron_ore") >= 5, "Tractor should stow the salvage in cargo.");
            Assert.DoesNotContain(server.SpaceEntitiesFor("Pilot"), e => e.Id == drop.Id); // drop consumed
        }
    }

    [Fact]
    public void TractorBeam_AimedPull_CollectsDrop_BeyondPassiveRange()
    {
        var server = NewServer("tractor-aim", r =>
        {
            r.FreeSpaceFlight = true;
            r.AsteroidDestruction = AsteroidDestructionMode.MiningOnly;
        }, out var repo);
        using (repo)
        {
            server.AddLocalPlayer("Pilot");
            server.Ship.Modules.Add("asteroid_breaker");
            server.Ship.Modules.Add("tractor_beam");
            server.EnterSpace("Pilot");

            // Tick BEFORE the shot (cooldown cycles, and a fresh drop is never passively swept mid-loop, #694).
            CombatEntity? drop = null;
            for (int i = 0; i < 24 && drop == null; i++)
            {
                server.TickForTest(2.0);
                var a = server.SpaceEntitiesFor("Pilot").FirstOrDefault(e => e.Kind == CombatEntityKind.Asteroid);
                if (a != null)
                {
                    server.FireWeapon("Pilot", "asteroid_breaker", a.Id);
                }

                drop = server.SpaceEntitiesFor("Pilot").FirstOrDefault(e => e.Kind == CombatEntityKind.ResourceDrop);
            }

            Assert.NotNull(drop);

            // Sit ~25 units away — outside the passive auto-collect radius (16), but inside the aimed reach (45).
            server.ShipMove("Pilot", drop!.Position.X + 25f, drop.Position.Y, drop.Position.Z);
            server.Tick(0.1); // passive sweep must NOT reach it
            Assert.Equal(0, server.Ship.Cargo.CountOf("iron_ore"));
            Assert.Contains(server.SpaceEntitiesFor("Pilot"), e => e.Id == drop.Id);

            // An aimed pull (the client locked this drop) reaches it.
            server.TractorPull("Pilot", drop.Id);
            Assert.True(server.Ship.Cargo.CountOf("iron_ore") >= 5, "Aimed tractor pull should stow the salvage.");
            Assert.DoesNotContain(server.SpaceEntitiesFor("Pilot"), e => e.Id == drop.Id);
        }
    }

    // ---------------- Planet enemies ----------------

    [Fact]
    public void PlanetEnemies_DoNotSpawnInCreative()
    {
        var server = NewServer("creative", r =>
        {
            r.GameMode = GameMode.Creative;
            r.PlanetEnemies = AlienActivity.Normal;
        }, out var repo);
        using (repo)
        {
            var p = server.AddLocalPlayer("Walker");
            p.State.AboardShip = false;
            server.Tick(10.0);
            Assert.Empty(server.PlanetEnemies);
        }
    }

    [Fact]
    public void PlanetEnemies_SpawnAndDamageNearbyPlayer()
    {
        var server = NewServer("planet", r =>
        {
            r.GameMode = GameMode.Survival;
            r.PlanetEnemies = AlienActivity.Normal;
        }, out var repo);
        using (repo)
        {
            var p = server.AddLocalPlayer("Walker");
            p.State.AboardShip = false;
            p.State.Position = new Vector3f(0, 64, 0);

            server.Tick(6.0); // spawn timer elapses -> 1 enemy near the player
            Assert.NotEmpty(server.PlanetEnemies);

            // Enemies now spawn a short distance away on the surface (not on top of the player); step up to
            // it so it is within proximity range and deals damage.
            var enemy = server.PlanetEnemies[0];
            p.State.Position = new Vector3f(enemy.Position.X, enemy.Position.Y, enemy.Position.Z);

            float before = p.State.Health;
            server.Tick(3.0); // now within proximity range -> damage
            Assert.True(p.State.Health < before);
        }
    }

    [Fact]
    public void AttackEntity_KillsPlanetEnemy_AndYieldsLoot()
    {
        var server = NewServer("attack", r =>
        {
            r.GameMode = GameMode.Survival;
            r.PlanetEnemies = AlienActivity.Normal;
        }, out var repo);
        using (repo)
        {
            var p = server.AddLocalPlayer("Walker");
            p.State.AboardShip = false;
            p.State.Position = new Vector3f(0, 64, 0);

            server.Tick(6.0);
            var enemy = server.PlanetEnemies.First(); // Creature, hull 30
            var id = enemy.Id;

            // Enemies spawn a short distance away now; close in so it is within attack reach.
            p.State.Position = new Vector3f(enemy.Position.X, enemy.Position.Y, enemy.Position.Z);

            // A punch — the bare hand or the starter drill alike (#2280, #2306) — deals 5 at most every 1.2 s, so a
            // 30-hull creature takes six punches with the cooldown waited out between them; the machine wanders in the
            // meantime, so each punch is thrown from beside it.
            for (int i = 0; i < 8 && server.PlanetEnemies.Any(e => e.Id == id); i++)
            {
                var target = server.PlanetEnemies.First(e => e.Id == id);
                p.State.Position = target.Position;
                server.AttackEntity("Walker", id);
                server.Tick(MeleeRules.FistCooldownSeconds + 0.1);
            }

            Assert.DoesNotContain(server.PlanetEnemies, e => e.Id == id);
            Assert.True(p.State.Inventory.CountOf("carbon") >= 2);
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
