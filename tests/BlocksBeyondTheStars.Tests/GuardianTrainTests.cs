// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The Guardian train (#4505–#4507): the Guardian line on new worlds (two long dark stations, a red line on the wire), the
/// five-wide Guardian wagons, the guards aboard that hold the train at its station, and the chase — a jetpack to start it,
/// the roof cannons before the head, the head's defeat with its crate and achievement, and the turn at the line's end with
/// the head leading behind a blackout.
/// </summary>
public sealed class GuardianTrainTests : IDisposable
{
    private const double Step = 0.25;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_guardiantrain_" + Guid.NewGuid().ToString("N"));
    private readonly GameContent _content = TestContent.Shared;

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_root, recursive: true); } catch { /* best-effort temp cleanup */ }
    }

    // ---------------- the shared rules (#4505/#4506) ----------------

    [Fact]
    public void TheGuardianWagons_AreFiveWide_TheirRidersClampedInThreeBlocks_AndTheKindIsOnTheNewGenerationOnly()
    {
        Assert.Equal(11, GuardianTrainRules.Wagons.Length);
        Assert.Equal(4, GuardianTrainRules.Wagons.Count(GuardianTrainRules.IsCannonWagon));
        Assert.True(GuardianTrainRules.IsHead(GuardianTrainRules.Wagons[0]));

        Assert.Equal(5, RailWagonLayout.WidthOf(GuardianTrainRules.WagonItem));
        Assert.Equal(RailWagonLayout.Width, RailWagonLayout.WidthOf("wagon_seats"));
        Assert.Equal(-2.5f, RailWagonLayout.GridOriginOf(GuardianTrainRules.CannonItem).X);
        var cells = RailWagonLayout.Cells(GuardianTrainRules.CannonItem, cab: false);
        Assert.Equal(4, cells.Max(c => c.X));
        Assert.Contains(cells, c => c.Y > RailWagonLayout.Height - 1); // the roof turret
        Assert.DoesNotContain(RailWagonLayout.Cells(GuardianTrainRules.Broken(GuardianTrainRules.CannonItem), cab: false), c => c.Block == "light_red");
        Assert.Empty(RailWagonLayout.WallSkin(GuardianTrainRules.WagonItem, cab: false));

        // Wider inside: 1.2 from the centre line (a passenger wagon 1.1); the walk-out margin follows.
        Assert.Equal(1.2f, RailRules.ClampLocal(new Vector3f(2f, 1f, 0f), GuardianTrainRules.WagonItem).X);
        Assert.Equal(RailRules.RiderHalfWidth, RailRules.ClampLocal(new Vector3f(2f, 1f, 0f), "wagon_seats").X);
        Assert.False(RailRules.OutsideWagon(new Vector3f(1.75f, 0f, 0f), GuardianTrainRules.WagonItem));
        Assert.True(RailRules.OutsideWagon(new Vector3f(1.75f, 0f, 0f), "wagon_seats"));

        Assert.True(GuardianTrainRules.TryParsePart(GuardianTrainRules.CannonId("train-x-3", 4), out string id, out int wagon, out bool head));
        Assert.Equal(("train-x-3", 4, false), (id, wagon, head));
        Assert.True(GuardianTrainRules.TryParsePart(GuardianTrainRules.HeadId("train-x-3"), out id, out wagon, out head));
        Assert.Equal(("train-x-3", 0, true), (id, wagon, head));
        Assert.False(GuardianTrainRules.TryParsePart("e17", out _, out _, out _));

        var kind = StructureTypeRules.Defaults.Get(StructureTypeRules.GuardianRail);
        Assert.Equal(WorldDescription.GuardianRailGeneration, kind.MinGeneration);
        Assert.Equal(GuardianTrainRules.Chance, kind.ChanceFor(WorldDescription.GuardianRailGeneration));

        // The station record names the Guardian hall, and reads back.
        string template = new SvGameServer.IntercityHallShape(RailHallPlatforms.Both, false, Guardian: true).Template(2);
        Assert.Equal("heading=2;guardian", template);
        Assert.True(SvGameServer.IntercityHallShape.TryParse(template, out int heading, out var shape));
        Assert.Equal(2, heading);
        Assert.True(shape.Guardian);
    }

    [Fact]
    public void AGuardianStation_IsLongEnoughForTheWholeTrain_WithTheIntercityMarkersAndTheGuardsPosts()
    {
        var station = GuardianStationGenerator.Generate(2, _content);
        Assert.Equal((GuardianStationGenerator.Width, GuardianStationGenerator.Length), (station.Width, station.Length));
        float train = RailRules.TrainSpan(GuardianTrainRules.Wagons.Length) + RailRules.WagonLength;
        Assert.True(GuardianStationGenerator.ExitPylonU - GuardianStationGenerator.EndPylonU > train, "the halted train stands inside the hall");
        Assert.Single(station.Markers, m => m.Type == RailStationGenerator.EndPylonMarker);
        Assert.Single(station.Markers, m => m.Type == RailStationGenerator.ExitPylonMarker);
        Assert.Single(station.Markers, m => m.Type == RailStationGenerator.StopMarker);
        Assert.Equal(GuardianTrainRules.StationRobots, station.Markers.Count(m => m.Type == GuardianStationGenerator.GuardMarker));
        Assert.Single(station.Markers, m => m.Type == GuardianStationGenerator.ArchiveMarker);
    }

    // ---------------- the line on new worlds (#4505) ----------------

    [Fact]
    public void ANewWorld_RollsItsGuardianLine_TwoGuardianStationsAndARedLine_AnOlderWorldNever()
    {
        bool placedOne = false;
        for (long seed = 1; seed <= 6 && !placedOne; seed++)
        {
            var server = Start("gen" + seed, seed, out var repo, c => c.PlaceSettlements = false);
            using (repo)
            {
                double roll = SvGameServer.GuardianRailRoll(seed, server.ActiveLocationId);
                if (roll >= GuardianTrainRules.Chance)
                {
                    Assert.Equal("skip", server.GuardianRailRecordForTest);
                    continue;
                }

                Assert.Equal("placed", server.GuardianRailRecordForTest);
                var line = server.GuardianRailForTest!.Value;
                Assert.Equal(2, line.Stations.Count);
                Assert.All(line.Stations, s => Assert.Equal(GuardianStationGenerator.Length, Math.Max(s.W, s.L)));
                var (a, b) = (line.Stations[0], line.Stations[1]);
                double apart = Math.Sqrt(Math.Pow(b.X - a.X, 2) + Math.Pow(b.Z - a.Z, 2));
                Assert.InRange(apart, GuardianTrainRules.MinStationDistance - 100, GuardianTrainRules.MaxStationDistance + 100);

                var wire = server.RailListForTest.Lines;
                Assert.Single(wire, l => l.Style == GuardianTrainRules.LineStyle);
                var p = server.AddLocalPlayer("Mapper");
                server.UncoverMapForTest(p.State.PlayerId);
                Assert.Equal(2, server.PlanetPoisForTest(p.State.PlayerId).Count(x => x.Type == "guardian_station"));
                placedOne = true;
            }
        }

        Assert.True(placedOne, "one of six seeds rolls a Guardian line");

        var old = Start("old", 1, out var oldRepo, c =>
        {
            c.PlaceSettlements = false;
            c.World.TerrainGeneration = WorldDescription.GuardianRailGeneration - 1;
        });
        using (oldRepo)
        {
            Assert.Equal("none", old.GuardianRailRecordForTest);
            Assert.Null(old.GuardianRailForTest);
        }
    }

    // ---------------- the guards aboard (#4506) ----------------

    [Fact]
    public void TheGuardianTrain_WaitsAtItsStation_WhileGuardsAreAboard_AndDepartsWhenTheLastFalls()
    {
        var server = StartWithGuardianLine("aboard", out var repo, out var p);
        using (repo)
        {
            var train = server.GuardianTrainForTest;
            Assert.NotNull(train);
            Assert.Equal(GuardianTrainRules.Wagons, train!.Wagons);
            Assert.True(train.Halted);
            var net = Assert.Single(server.NetTrainsForTest(), t => t.Id == train.Id);
            Assert.Equal(GuardianTrainRules.TrainKind, net.Kind);
            Assert.Equal(GuardianTrainRules.PhaseWaiting, server.GuardianTrainPhaseForTest);

            // A player walks up: the guards wake aboard — one per wagon behind the head, two of them Archive Guardians.
            var (pos3, _) = server.WagonPoseForTest(train.Id, 3)!.Value;
            p.State.Position = pos3;
            server.TickGuardianTrainsForTest(Step);
            var guards = server.GuardianTrainHereForTest.ToList();
            Assert.Equal(GuardianTrainRules.Wagons.Length - 1, guards.Count);
            Assert.Equal(GuardianTrainRules.ArchiveGuardsAboard, guards.Count(g => g.EnemyKey == EnemyCatalog.ArchiveGuard));

            // Boarding wagon 3: inside the wider wagon the rider stands up to 1.2 from the centre line.
            server.EnterTrainForTest(p.State.PlayerId, train.Id, 3);
            Assert.Equal(RailRules.FrameId(train.Id, 3), p.State.InTrain);
            server.FramedMoveForTest(p.State.PlayerId, p.State.InTrain, new Vector3f(1.5f, 0f, 0.5f));
            Assert.Equal(GuardianTrainRules.RiderHalfWidth, p.State.TrainLocalX, 3);
            Assert.Equal(RailRules.FrameId(train.Id, 3), p.State.InTrain); // still aboard (a passenger wagon would have let go)

            // While one guard stands, the train waits; the last one falls and it departs.
            foreach (var g in guards.Skip(1))
            {
                server.HitGuardianTrainPartForTest(p, g, 10000f);
            }

            server.TickGuardianTrainsForTest(Step);
            Assert.True(train.Halted);
            Assert.Equal(GuardianTrainRules.PhaseWaiting, server.GuardianTrainPhaseForTest);
            server.HitGuardianTrainPartForTest(p, guards[0], 10000f);
            server.TickGuardianTrainsForTest(Step);
            Assert.Equal(GuardianTrainRules.PhaseRunning, server.GuardianTrainPhaseForTest);
            Assert.False(train.Halted);
            Assert.Empty(server.GuardianTrainHereForTest);
        }
    }

    // ---------------- the chase (#4507) ----------------

    [Fact]
    public void TheChase_NeedsAJetpack_TheCannonsShieldTheHead_AndTheBrokenHeadHaltsTheTrainWithItsCrate()
    {
        var server = StartWithGuardianLine("chase", out var repo, out var p);
        using (repo)
        {
            var train = RunningTrain(server, p);

            // No jetpack: VEGA asks for one, nobody boards.
            var (pos0, _) = server.WagonPoseForTest(train.Id, 0)!.Value;
            p.State.Position = pos0;
            server.EnterTrainForTest(p.State.PlayerId, train.Id, 0);
            Assert.Equal(string.Empty, p.State.InTrain);
            Assert.Equal(GuardianTrainRules.PhaseRunning, server.GuardianTrainPhaseForTest);

            // With a jetpack on: the chase — the player flies in the head's frame, the train runs slower and halts nowhere.
            TestGear.Wear(p.State, "jetpack");
            p.State.Position = server.WagonPoseForTest(train.Id, 0)!.Value.Pos;
            server.EnterTrainForTest(p.State.PlayerId, train.Id, 0);
            Assert.Equal(GuardianTrainRules.PhaseChase, server.GuardianTrainPhaseForTest);
            Assert.Contains(p.State.PlayerId, server.NetTrainsForTest().Single(t => t.Id == train.Id).Chasers);
            Assert.False(train.Autopilot);
            Assert.Equal(GuardianTrainRules.ChaseSpeed, train.Speed);
            server.FramedMoveForTest(p.State.PlayerId, p.State.InTrain, new Vector3f(6f, 4f, -20f)); // far outside any wagon box
            Assert.Equal(6f, p.State.TrainLocalX, 3);
            Assert.Equal(RailRules.FrameId(train.Id, 0), p.State.InTrain);

            var parts = server.GuardianTrainHereForTest.ToList();
            var head = Assert.Single(parts, e => e.EnemyKey == GuardianTrainRules.HeadVariant);
            var cannons = parts.Where(e => e.EnemyKey == GuardianTrainRules.CannonVariant).ToList();
            Assert.Equal(4, cannons.Count);

            // The head shrugs off every blow while a cannon fires.
            server.HitGuardianTrainPartForTest(p, head, 50f);
            Assert.Equal(GuardianTrainRules.HeadHealth, head.Hull);
            foreach (var c in cannons)
            {
                server.HitGuardianTrainPartForTest(p, c, GuardianTrainRules.CannonHealth);
            }

            Assert.All(train.Wagons.Where(GuardianTrainRules.IsCannonWagon), w => Assert.True(GuardianTrainRules.IsBroken(w)));
            Assert.Equal(0, server.GuardianTrainStatusForTest!.CannonsLeft);

            // Now the head: at zero it breaks, the train halts for good, the chaser has the achievement and the crate.
            server.HitGuardianTrainPartForTest(p, head, GuardianTrainRules.HeadHealth);
            Assert.Equal(GuardianTrainRules.PhaseBroken, server.GuardianTrainPhaseForTest);
            Assert.True(train.Halted);
            Assert.True(GuardianTrainRules.IsBroken(train.Wagons[0]));
            Assert.Equal(string.Empty, p.State.InTrain);
            Assert.Equal(1, p.State.AchievementCounters.GetValueOrDefault(GuardianTrainRules.DefeatCounter));
            Assert.True(p.State.Inventory.CountOf("guardian_plate") > 0 || CrateNear(server, head.Position), "the loot crate (or the backpack)");

            // A beaten train is away for its cooldown: once it is gone, no new one comes.
            p.State.AboardShip = true; // the player flies off: nobody is near any more
            for (double t = 0; t < GuardianTrainRules.ResetSeconds + 5; t += 1.0)
            {
                server.TickGuardianTrainsForTest(1.0);
            }

            Assert.Null(server.GuardianTrainForTest);
        }
    }

    [Fact]
    public void InHardSurvival_TheGuardsAndTheRoofCannons_DoHalfAsMuchAgain()
    {
        // #4674: every Guardian but the scan drones.
        var server = StartWithGuardianLine("hardmode", out var repo, out var p);
        using (repo)
        {
            // One guard aboard the standing train, the player beside it.
            var train = server.GuardianTrainForTest!;
            p.State.Position = server.WagonPoseForTest(train.Id, 3)!.Value.Pos;
            server.TickGuardianTrainsForTest(Step);
            var guard = server.GuardianTrainHereForTest.First(g => g.EnemyKey is EnemyCatalog.GuardianRobot or EnemyCatalog.GuardianLaser);
            foreach (var g in server.GuardianTrainHereForTest.Where(g => g != guard).ToList())
            {
                server.HitGuardianTrainPartForTest(p, g, 10000f);
            }

            float LossIn(string mode)
            {
                server.ApplyWorldModeForTest(mode);
                server.AdvanceUptimeForTest(GuardianTrainRules.CannonInterval * 2); // every cannon has reloaded
                p.State.GodMode = false;
                p.State.Health = 100f;
                server.TickGuardianTrainsForTest(Step);
                p.State.GodMode = true;
                return 100f - p.State.Health;
            }

            p.State.Position = guard.Position;
            Assert.Equal(guard.DamagePerSecond * (float)Step, LossIn("explorer"), 3);
            p.State.Position = guard.Position;
            Assert.Equal(guard.DamagePerSecond * (float)Step * 1.5f, LossIn("hard"), 3);

            // The chase: the roof cannons in reach fire at the player beside the head.
            train = RunningTrain(server, p);
            TestGear.Wear(p.State, "jetpack");
            p.State.Position = server.WagonPoseForTest(train.Id, 0)!.Value.Pos;
            server.EnterTrainForTest(p.State.PlayerId, train.Id, 0);
            Assert.Equal(GuardianTrainRules.PhaseChase, server.GuardianTrainPhaseForTest);
            float volley = LossIn("explorer");
            Assert.True(volley >= GuardianTrainRules.CannonDamage - 0.001f, "a cannon hits: " + volley);
            Assert.Equal(volley * 1.5f, LossIn("hard"), 3);
        }
    }

    [Theory]
    [InlineData("rocket_glider", true)] // #4919: a rocket is a rocket
    [InlineData("glider", false)]
    public void TheChase_AsksForARocketOnTheBack_NotForTheJetpackByName(string worn, bool chases)
    {
        var server = StartWithGuardianLine("chase_" + worn, out var repo, out var p);
        using (repo)
        {
            var train = RunningTrain(server, p);
            TestGear.Wear(p.State, worn);
            p.State.Position = server.WagonPoseForTest(train.Id, 0)!.Value.Pos;
            server.EnterTrainForTest(p.State.PlayerId, train.Id, 0);
            Assert.Equal(chases ? GuardianTrainRules.PhaseChase : GuardianTrainRules.PhaseRunning, server.GuardianTrainPhaseForTest);
        }
    }

    [Fact]
    public void AChasedTrain_TurnsAtTheLineEnd_WithItsHeadLeading_BehindABlackout()
    {
        var server = StartWithGuardianLine("turn", out var repo, out var p);
        using (repo)
        {
            var train = RunningTrain(server, p);
            TestGear.Wear(p.State, "jetpack");
            p.State.Position = server.WagonPoseForTest(train.Id, 0)!.Value.Pos;
            server.EnterTrainForTest(p.State.PlayerId, train.Id, 0);
            Assert.Equal(GuardianTrainRules.PhaseChase, server.GuardianTrainPhaseForTest);
            int facing = train.Facing;
            Assert.Equal(facing, train.Direction); // it leaves head first

            for (double t = 0; t < 200 && train.Facing == facing; t += Step)
            {
                server.RunTrainsForTest(Step);
            }

            Assert.Equal(-facing, train.Facing);
            Assert.Equal(train.Facing, train.Direction); // the head leads the other way
            Assert.True(server.GuardianTrainStatusForTest!.BlackoutSeconds > 0f);
            Assert.Equal(GuardianTrainRules.PhaseChase, server.GuardianTrainStatusForTest.Phase);
            Assert.Equal(RailRules.FrameId(train.Id, 0), p.State.InTrain); // the chaser was pulled along
        }
    }

    // ---------------- the admin teleport (#4515) ----------------

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void TheArrivalSpot_IsFreePlatformFloor_ClearOfTheWagonsAndTheGuardsPosts_InEveryHeading(int heading)
    {
        var station = GuardianStationGenerator.Generate(heading, _content);
        var (x, z) = GuardianStationGenerator.ToStructure(heading, GuardianStationGenerator.StopU, GuardianStationGenerator.ArrivalV);
        Assert.NotEqual(0, station.Get(x, 0, z));
        Assert.Equal(0, station.Get(x, 1, z));
        Assert.Equal(0, station.Get(x, 2, z));
        Assert.DoesNotContain(station.Markers, m => m.LocalPos.X == x && m.LocalPos.Z == z);
        float acrossTheTrack = GuardianStationGenerator.ArrivalV - GuardianStationGenerator.TrackV;
        Assert.True(acrossTheTrack > (RailWagonLayout.WidthOf(GuardianTrainRules.WagonItem) / 2f) + 1f, "beside the train, not in it");
    }

    [Fact]
    public void TpGuardianStation_ReachesBothStations_TheFirstIsWhereTheTrainWaits_AndTheGermanWordsWork()
    {
        var server = StartWithGuardianLine("tp", out var repo, out var p, cheats: true);
        using (repo)
        {
            var targets = server.TeleportTargetsForTest(p.State.PlayerId).Where(t => t.Kind == "guardianstation").ToList();
            Assert.Equal(new[] { 1, 2 }, targets.Select(t => t.Number));
            Assert.All(targets, t => Assert.Contains("Guardian Station", t.Label, StringComparison.Ordinal)); // the map's name

            var halls = server.GuardianRailForTest!.Value.Stations;
            for (int i = 0; i < 2; i++)
            {
                var (at, hall) = (targets[i].Position, halls[i]);
                Assert.InRange(at.X - hall.X, 0f, hall.W);
                Assert.InRange(at.Z - hall.Z, 0f, hall.L);
                var feet = new Vector3i((int)Math.Floor(at.X), (int)Math.Floor(at.Y), (int)Math.Floor(at.Z));
                Assert.False(server.World.GetBlock(new Vector3i(feet.X, feet.Y - 1, feet.Z)).IsAir, "the platform is under the feet");
                Assert.True(server.World.GetBlock(feet).IsAir && server.World.GetBlock(new Vector3i(feet.X, feet.Y + 1, feet.Z)).IsAir);
            }

            // The train waits at the first station: its middle wagon is a few steps away, the other station is far off.
            var middle = server.WagonPoseForTest(server.GuardianTrainForTest!.Id, GuardianTrainRules.Wagons.Length / 2)!.Value.Pos;
            Assert.InRange(FlatDistance(middle, targets[0].Position), 3f, 12f);
            Assert.True(FlatDistance(middle, targets[1].Position) > 150f);

            foreach (var (words, number) in new[]
            {
                ("guardianstation", 1), ("guardianstation2", 2), ("guardianstation 2", 2), ("Wächterbahnhof", 1),
                ("waechterbahnhof 2", 2), ("wächter-bahnhof2", 2), ("wächterzug", 1), ("guardiantrain", 1),
            })
            {
                p.State.Position = new Vector3f(0f, 500f, 0f);
                server.HandleForTest(p, new AdminCommandIntent { Command = "teleport_to_named", StringArg = words });
                Assert.True(FlatDistance(p.State.Position, targets[number - 1].Position) < 0.01f, words);
            }

            // Past the second one there is none: nobody is moved.
            p.State.Position = new Vector3f(0f, 500f, 0f);
            server.HandleForTest(p, new AdminCommandIntent { Command = "teleport_to_named", StringArg = "guardianstation 3" });
            Assert.Equal(new Vector3f(0f, 500f, 0f), p.State.Position);
        }
    }

    [Fact]
    public void AWorldWithoutAGuardianLine_OffersNoSuchTarget()
    {
        var server = Start("tpnone", 7, out var repo, c =>
        {
            c.PlaceSettlements = false;
            c.PlaceIntercityRail = false;
        });
        using (repo)
        {
            var p = server.AddLocalPlayer("Justus");
            Assert.DoesNotContain(server.TeleportTargetsForTest(p.State.PlayerId), t => t.Kind == "guardianstation");
        }
    }

    // ---------------- helpers ----------------

    private static float FlatDistance(Vector3f a, Vector3f b)
        => (float)Math.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Z - b.Z) * (a.Z - b.Z)));

    private SvGameServer Start(string save, long seed, out SqliteWorldRepository repo, Action<ServerConfig>? configure = null)
    {
        repo = new SqliteWorldRepository(new SaveGamePaths(_root, save));
        var config = new ServerConfig
        {
            WorldName = save,
            Seed = seed,
            StartPlanet = "salt_flats", // flat, no water
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
            PlaceWrecks = false,
        };
        config.World.TerrainGeneration = WorldDescription.CurrentTerrainGeneration;
        configure?.Invoke(config);
        var server = new SvGameServer(config, _content, new LoopbackServerTransport(new LoopbackLink()), repo);
        server.Start();
        return server;
    }

    /// <summary>A flat world whose only line is a Guardian line handed in (no rolled lines), its train made.</summary>
    private SvGameServer StartWithGuardianLine(string save, out SqliteWorldRepository repo, out PlayerSession player, bool cheats = false)
    {
        var server = Start(save, 7, out repo, c =>
        {
            c.PlaceSettlements = false;
            c.PlaceIntercityRail = false;
            if (cheats)
            {
                c.Rules = new GameRules { AdminCheats = true, AllowCheatsInSurvival = true };
            }
        });
        player = server.AddLocalPlayer("Justus");
        player.State.GodMode = true; // nothing knocks the player out in these tests
        player.State.AboardShip = false; // on foot on the surface
        var (padX, _, padZ) = server.LandingPadForTest(0);
        var route = new SvGameServer.IntercityGivenRoute(GuardianTrainRules.LineIndex) { Guardian = true };
        route.Stops.Add(new SvGameServer.IntercityGivenStop("A", padX + 150, padZ + 40));
        route.Stops.Add(new SvGameServer.IntercityGivenStop("B", padX + 450, padZ + 40));
        var plan = server.PlaceGivenIntercityRouteForTest(route, SvGameServer.IntercityLimits.Rolled(WorldDescription.CurrentTerrainGeneration), out string why);
        Assert.True(plan is not null, why);
        Assert.True(plan!.Guardian);
        server.TickGuardianTrainsForTest(Step); // the system makes the train at its station
        return server;
    }

    /// <summary>The train with its guards beaten, running; the player beside it.</summary>
    private static SvGameServer.ServerTrain RunningTrain(SvGameServer server, PlayerSession p)
    {
        var train = server.GuardianTrainForTest!;
        p.State.Position = server.WagonPoseForTest(train.Id, 3)!.Value.Pos;
        server.TickGuardianTrainsForTest(Step);
        foreach (var g in server.GuardianTrainHereForTest.ToList())
        {
            server.HitGuardianTrainPartForTest(p, g, 10000f);
        }

        server.TickGuardianTrainsForTest(Step);
        Assert.Equal(GuardianTrainRules.PhaseRunning, server.GuardianTrainPhaseForTest);
        return train;
    }

    private static bool CrateNear(SvGameServer server, Vector3f at)
    {
        for (int dx = -9; dx <= 9; dx++)
        {
            for (int dz = -9; dz <= 9; dz++)
            {
                for (int dy = -50; dy <= 3; dy++)
                {
                    var cell = new Vector3i((int)Math.Floor(at.X) + dx, (int)Math.Floor(at.Y) + dy, (int)Math.Floor(at.Z) + dz);
                    if (server.World.GetBlock(cell) is var b && !b.IsAir && TestContent.Shared.BlockById(b)?.Key == "crate")
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }
}
