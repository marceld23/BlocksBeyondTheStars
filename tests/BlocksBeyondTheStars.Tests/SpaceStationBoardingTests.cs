// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// Boardable space stations: neutral contacts in space that can be docked with, stamping a
/// procedural voxel station interior with vendor/mission-board markers.
/// </summary>
public sealed class SpaceStationBoardingTests : IDisposable
{
    private readonly string _root;
    private readonly GameContent _content;

    public SpaceStationBoardingTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "bbts_stations_" + Guid.NewGuid().ToString("N"));
        _content = ContentLoader.LoadFromDirectory(TestPaths.DataDir());
    }

    private SvGameServer Started(out SqliteWorldRepository repo)
    {
        repo = new SqliteWorldRepository(new SaveGamePaths(_root, "stations"));
        var st = new LoopbackServerTransport(new LoopbackLink());
        var config = new ServerConfig
        {
            WorldName = "stations",
            Seed = 42,
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
            PlaceSettlements = false,
            PlaceWrecks = false,
            World = new WorldDescription { SpaceStations = Frequency.Frequent },
        };
        config.Rules.FreeSpaceFlight = true;

        var server = new SvGameServer(config, _content, st, repo);
        server.Start();
        return server;
    }

    private static CombatEntity BoardFirstStation(SvGameServer server, string playerId)
    {
        server.EnterSpace(playerId);
        var station = server.SpaceEntitiesFor(playerId).First(e => e.Kind == CombatEntityKind.SpaceStation);
        // Stations now park well above the orbital plane (clear of every planet) — fly up to one
        // before docking, exactly like a player would (the board range check is real).
        server.ShipMove(playerId, station.Position.X, station.Position.Y, station.Position.Z - 8f);
        server.BoardStation(playerId, station.Id);
        return station;
    }

    [Fact]
    public void EnterSpace_IncludesNeutralStationContact()
    {
        var server = Started(out var repo);
        using (repo)
        {
            server.AddLocalPlayer("Pilot");
            server.EnterSpace("Pilot");

            var station = server.SpaceEntitiesFor("Pilot").FirstOrDefault(e => e.Kind == CombatEntityKind.SpaceStation);

            Assert.NotNull(station);
            Assert.False(station!.Hostile);
            Assert.False(string.IsNullOrWhiteSpace(station.Name));
        }
    }

    [Fact]
    public void BoardStation_StampsInterior_AndMovesPlayerInside()
    {
        var server = Started(out var repo);
        using (repo)
        {
            var pilot = server.AddLocalPlayer("Pilot");
            var station = BoardFirstStation(server, "Pilot");

            Assert.False(server.InSpace("Pilot"));
            Assert.True(server.InStation("Pilot"));
            Assert.False(pilot.State.AboardShip);
            Assert.Contains(server.SpaceStationMarkers, m => m.Type == "vendor");
            Assert.Contains(server.SpaceStationMarkers, m => m.Type == "mission_board");

            bool solidNearby = false;
            var pos = pilot.State.Position.ToBlock();
            for (int dx = -6; dx <= 6 && !solidNearby; dx++)
                for (int dy = -2; dy <= 6 && !solidNearby; dy++)
                    for (int dz = -6; dz <= 6 && !solidNearby; dz++)
                    {
                        if (!server.World.GetBlock(new Vector3i(pos.X + dx, pos.Y + dy, pos.Z + dz)).IsAir)
                        {
                            solidNearby = true;
                        }
                    }

            Assert.True(solidNearby, $"Boarding {station.Name} should stamp real station blocks.");
        }
    }

    /// <summary>#2491: the repeatable cable run (a board job, <c>offerAt: any</c>) is offered at a station's mission board
    /// as well as a settlement's — and taken there.</summary>
    [Fact]
    public void SupplyCables_IsOfferedAndTakenAtAStationBoard()
    {
        var server = Started(out var repo);
        using (repo)
        {
            var pilot = server.AddLocalPlayer("Pilot");
            Assert.DoesNotContain("supply_cables", server.VisibleMissionIdsForTest("Pilot"));
            BoardFirstStation(server, "Pilot");
            pilot.State.Position = server.SpaceStationMarkers.First(m => m.Type == "mission_board").Pos;

            Assert.Contains("supply_cables", server.VisibleMissionIdsForTest("Pilot"));
            server.AcceptMission("Pilot", "supply_cables");
            Assert.Contains(pilot.State.Missions, m => m.MissionId == "supply_cables");
        }
    }

    [Fact]
    public void BoardStation_PutsPlayerInOwnVoidWorld_OnSolidGround_WithLifeSupport()
    {
        var server = Started(out var repo);
        using (repo)
        {
            var pilot = server.AddLocalPlayer("Pilot");
            BoardFirstStation(server, "Pilot");

            // The station is now its OWN location (a void world), not the planet.
            Assert.StartsWith("station:", pilot.CurrentLocationId);
            Assert.StartsWith("station:", server.World.LocationId);

            // Solid floor directly under the spawn (the floor pad) — the player can't fall through.
            var feet = pilot.State.Position.ToBlock();
            Assert.False(server.World.GetBlock(new Vector3i(feet.X, feet.Y - 1, feet.Z)).IsAir,
                "Expected solid ground directly below the station spawn.");

            // Life support: oxygen does not drain inside the station.
            pilot.State.Oxygen = 80f;
            server.TickForTest(2.0);
            Assert.True(pilot.State.Oxygen >= 80f, "Oxygen should not drain inside a station (life support).");
        }
    }

    [Fact]
    public void BoardStation_PopulatesItWithCrewNpcs()
    {
        var server = Started(out var repo);
        using (repo)
        {
            server.AddLocalPlayer("Pilot");
            Assert.Equal(0, server.NpcCount); // no settlements in this config → no NPCs yet

            BoardFirstStation(server, "Pilot");

            // The station is now inhabited: at least a vendor + a quartermaster at their markers.
            Assert.True(server.NpcCount >= 2, $"Expected station crew, got {server.NpcCount}.");
            Assert.Contains(server.NpcSnapshots, n => n.Role == "vendor");
            Assert.Contains(server.NpcSnapshots, n => n.Role == "quartermaster");

            // The vendor crew stands at the station's vendor marker (its interior, not the surface).
            var vendorMarker = server.SpaceStationMarkers.First(m => m.Type == "vendor");
            Assert.Contains(server.NpcSnapshots, n => n.Role == "vendor" && n.Home.DistanceSquared(vendorMarker.Pos) < 1f);

            // Beyond the marker crew, the station is populated with extra wandering civilians.
            Assert.True(server.NpcCount >= 4, $"Expected extra civilians, got {server.NpcCount}.");
            Assert.Contains(server.NpcSnapshots, n => n.Role == "settler");
        }
    }

    [Fact]
    public void DockingAStationOnAnEva_KeepsTheShipFloating_AndUndockReturnsToEva()
    {
        var server = Started(out var repo);
        using (repo)
        {
            var pilot = server.AddLocalPlayer("Pilot");
            var p = pilot.State;
            server.EnterSpace("Pilot");
            p.InEva = true; // floating on a spacewalk next to the parked ship

            var station = server.SpaceEntitiesFor("Pilot").First(e => e.Kind == CombatEntityKind.SpaceStation);
            server.ShipMove("Pilot", station.Position.X, station.Position.Y, station.Position.Z - 8f); // float over
            server.BoardStation("Pilot", station.Id);
            Assert.True(server.InStation("Pilot"));
            Assert.False(p.InEva); // inside the station now — the spacewalk ended

            server.LeaveStation("Pilot");
            Assert.True(server.InSpace("Pilot")); // back in the flight view
            Assert.True(p.InEva);                 // floating again next to the ship that waited in space
        }
    }

    [Fact]
    public void Station_NeverSpawnsHostilesOrWildlife_OnlyPeacefulNpcs()
    {
        var server = Started(out var repo);
        using (repo)
        {
            // Hostile aliens fully enabled — they would normally spawn near a player on a surface.
            var pilot = server.AddLocalPlayer("Pilot");
            BoardFirstStation(server, "Pilot");
            Assert.True(server.InStation("Pilot"));

            // Tick well past any spawn interval while standing on the station (a void world).
            for (int i = 0; i < 10; i++)
            {
                server.TickForTest(60.0);
            }

            Assert.Empty(server.PlanetEnemies); // no hostile aliens aboard the station
            Assert.Empty(server.Creatures);     // no wandering wildlife either
            Assert.True(server.NpcCount > 0);   // only the peaceful station crew lives here
        }
    }

    [Fact]
    public void LeaveStation_UndocksBackIntoSpaceFlight()
    {
        var server = Started(out var repo);
        using (repo)
        {
            var pilot = server.AddLocalPlayer("Pilot");
            string planetLoc = pilot.CurrentLocationId;
            BoardFirstStation(server, "Pilot");
            Assert.True(server.InStation("Pilot"));

            server.LeaveStation("Pilot");

            Assert.False(server.InStation("Pilot"));
            Assert.True(server.InSpace("Pilot"));               // back in the ship's space view, not on foot
            Assert.Equal(planetLoc, pilot.CurrentLocationId);   // the world underneath is the orbited planet
            Assert.True(pilot.State.AboardShip);
        }
    }

    [Fact]
    public void QuittingAboardAStation_AndComingStraightBack_RejoinsOnTheStation()
    {
        // #1925: "When I quit on a space station and go straight back in, I'm on the planet where I last landed."
        var server = Started(out var repo);
        using (repo)
        {
            var pilot = server.AddLocalPlayer("Pilot");
            BoardFirstStation(server, "Pilot");
            string stationLoc = pilot.CurrentLocationId;
            var spot = pilot.State.Position;
            Assert.StartsWith("station:", stationLoc);

            server.DisconnectLocalPlayerForTest("Pilot");
            Assert.False(server.InSpace("Pilot")); // the leaver is no longer relaunched into a space instance

            var back = server.AddLocalPlayer("Pilot");

            Assert.True(server.InStation("Pilot"));
            Assert.False(server.InSpace("Pilot"));
            Assert.Equal(stationLoc, back.CurrentLocationId);
            Assert.False(back.State.AboardShip);
            Assert.True(System.MathF.Abs(back.State.Position.X - spot.X) < 0.01f
                && System.MathF.Abs(back.State.Position.Y - spot.Y) < 0.01f
                && System.MathF.Abs(back.State.Position.Z - spot.Z) < 0.01f,
                $"rejoined at {back.State.Position}, saved at {spot}");
            Assert.Contains(server.SpaceStationMarkers, m => m.Type == "vendor"); // the interior is stamped again

            // …and undocking still returns to space flight around a real body.
            server.LeaveStation("Pilot");
            Assert.True(server.InSpace("Pilot"));
            Assert.False(back.CurrentLocationId.StartsWith("station:", System.StringComparison.Ordinal));
        }
    }

    [Fact]
    public void AServerRestartWhileAboardAStation_KeepsThePlayerOnIt()
    {
        string stationLoc;
        var server = Started(out var repo);
        using (repo)
        {
            var pilot = server.AddLocalPlayer("Pilot");
            BoardFirstStation(server, "Pilot");
            stationLoc = pilot.CurrentLocationId;
            server.Stop(); // the singleplayer quit: the local server saves everyone still aboard
        }

        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();

        var again = Started(out var repo2);
        using (repo2)
        {
            var back = again.AddLocalPlayer("Pilot");

            Assert.True(again.InStation("Pilot"));
            Assert.Equal(stationLoc, back.CurrentLocationId);
            Assert.False(back.State.AboardShip);
        }
    }

    [Fact]
    public void StationCrew_StandsOnTheDeck_NotFloating()
    {
        var server = Started(out var repo);
        using (repo)
        {
            server.AddLocalPlayer("Pilot");
            BoardFirstStation(server, "Pilot");

            // Every crew member's feet sit exactly on the floor grid (integer Y, no +0.5 hover) with solid
            // deck directly below — i.e. standing on the deck, never floating above it.
            foreach (var npc in server.NpcSnapshots)
            {
                Assert.True(npc.Home.Y == (float)System.Math.Floor(npc.Home.Y),
                    $"NPC {npc.Role} Y {npc.Home.Y} should sit on the floor grid, not the centred marker.");
                var feet = npc.Home.ToBlock();
                Assert.False(server.World.GetBlock(new Vector3i(feet.X, feet.Y - 1, feet.Z)).IsAir,
                    $"NPC {npc.Role} should have solid deck under its feet.");
            }
        }
    }

    [Fact]
    public void StationVendor_OpensTheMarket()
    {
        var server = Started(out var repo);
        using (repo)
        {
            var pilot = server.AddLocalPlayer("Trader");
            BoardFirstStation(server, "Trader");
            var marker = server.SpaceStationMarkers.First(m => m.Type == "vendor");
            var vendor = server.NpcSnapshots.Where(n => n.Role == "vendor")
                .OrderBy(n => (n.Pos.X - marker.Pos.X) * (n.Pos.X - marker.Pos.X) + (n.Pos.Z - marker.Pos.Z) * (n.Pos.Z - marker.Pos.Z)).First();
            pilot.State.Position = new Vector3f(vendor.Pos.X + 1f, vendor.Pos.Y, vendor.Pos.Z);
            server.SetCreditsForTest("Trader", 1000);
            int titanium = pilot.State.Inventory.CountOf("titanium_ore");

            var place = server.MarketPlaceForTest("Trader", vendor.Id);
            Assert.Equal(string.Empty, place.Refusal);
            Assert.StartsWith("station|", place.Key, StringComparison.Ordinal); // the station's own stock and purse
            var bought = MarketTestWorld.BuyOn(server, "Trader", vendor.Id, "titanium_ore", 1);

            Assert.True(bought.Success, bought.Reason);
            Assert.Equal(titanium + 1, pilot.State.Inventory.CountOf("titanium_ore"));
            Assert.Equal(1000 + bought.Credits, server.CreditsForTest("Trader"));
        }
    }

    [Fact]
    public void StationCrew_TalksToAStranger()
    {
        // #2673 (reported at Zoozre Station's trader): every trader dialogue needed "known", so a newcomer's "Talk" was only
        // the greeting bubble — or nothing inside its cooldown. The station's trader and quartermaster open their hellos.
        var server = Started(out var repo);
        using (repo)
        {
            var pilot = server.AddLocalPlayer("Newcomer");
            BoardFirstStation(server, "Newcomer");
            // The crew in spawn order: a plain trader (no story face, which talks its own lines first, and no profession,
            // which has its own job talk) and the quartermaster.
            var crew = server.NpcRosterForTest().Zip(server.NpcJobsForTest, (r, j) => (r.Id, r.Role, r.CharacterId, j.Job)).ToList();
            int Pick(string role) => crew.First(n => n.Role == role && n.CharacterId.Length == 0
                && BlocksBeyondTheStars.Shared.Definitions.NpcProfessions.ByJob(n.Job) is null).Id;

            int vendor = Pick("vendor");
            pilot.State.Position = server.NpcSnapshots.First(n => n.Id == vendor).Pos;
            server.TalkToNpcForTest("Newcomer", vendor);
            Assert.Equal(("vendor_hello", 0), server.ActiveDialogForTest("Newcomer"));

            int quartermaster = Pick("quartermaster");
            pilot.State.Position = server.NpcSnapshots.First(n => n.Id == quartermaster).Pos;
            server.TalkToNpcForTest("Newcomer", quartermaster);
            Assert.Equal(("quartermaster_hello", 0), server.ActiveDialogForTest("Newcomer"));
        }
    }

    [Fact]
    public void StationMissions_AreBoardGated()
    {
        var server = Started(out var repo);
        using (repo)
        {
            var pilot = server.AddLocalPlayer("Runner");
            BoardFirstStation(server, "Runner");
            string missionId = server.StationMissionIds.First();

            pilot.State.Position = new Vector3f(0, 0, 0);
            server.AcceptMission("Runner", missionId);
            Assert.DoesNotContain(pilot.State.Missions, m => m.MissionId == missionId);

            pilot.State.Position = server.SpaceStationMarkers.First(m => m.Type == "mission_board").Pos;
            server.AcceptMission("Runner", missionId);
            Assert.Contains(pilot.State.Missions, m => m.MissionId == missionId);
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
