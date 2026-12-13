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
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The training robots and their room (#4376): a station from medium size up may be built from a kit with a training room —
/// in a new world only — and the robots in it answer a hit without ever hurting anybody, go down, get up again and leave
/// nothing behind; in Peaceful too, and no other system sees them.
/// </summary>
public sealed class TrainingGuardianTests : IDisposable
{
    private const double Step = 0.25;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_training_" + Guid.NewGuid().ToString("N"));
    private readonly GameContent _content = TestContent.Shared;

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_root, recursive: true); } catch { /* best-effort temp cleanup */ }
    }

    // ---------------- the room ----------------

    private StructureTemplate? ByKey(string key) => _content.TemplateByKey(StructureKit.KindStation, key);

    [Fact]
    public void FromMediumUp_EveryPurposeHasAKitWithATrainingRoom_ForNewWorldsOnly()
    {
        var kits = _content.StructureKits.Where(k => k.Kind == StructureKit.KindStation && k.Key.EndsWith("_2", StringComparison.Ordinal)).ToList();
        Assert.Equal(4 * StationPurposes.All.Length, kits.Count);
        foreach (var kit in kits)
        {
            Assert.Equal(WorldDescription.TrainingRoomGeneration, kit.MinTerrainGeneration);
            var plain = _content.KitByKey(kit.Key[..^1] + "1")!;
            Assert.True(kit.Weight < plain.Weight, $"{kit.Key}: a station with a training room is the rarer one");
            for (long seed = 1; seed <= 4; seed++)
            {
                var station = StationKitComposer.Compose(kit, ByKey, seed, _content, out var composition, out var failure, kit.Purposes[0], 0);
                Assert.True(station != null, $"{kit.Key} seed {seed}: {failure}");
                Assert.Contains(composition.Modules, m => m.Key == $"st_{kit.Tier}_training");
                int robots = station!.Markers.Count(m => m.Type == TrainingGuardianSystem.Marker);
                Assert.True(robots >= 2, $"{kit.Key} seed {seed}: {robots} robots");
            }
        }
    }

    [Fact]
    public void ATrainingRobot_StandsOnTheDeck_WithRoomForItsHeadAndASideStep()
    {
        foreach (string tier in new[] { "medium", "large", "huge", "colossal" })
        {
            var room = ByKey($"st_{tier}_training")!;
            bool Solid(int x, int y, int z) => room.Cells.Any(c => c.Kind == "block" && c.X == x && c.Y == y && c.Z == z);
            var posts = room.Cells.Where(c => c.Kind == "marker" && c.Id == TrainingGuardianSystem.Marker).ToList();
            Assert.NotEmpty(posts);
            foreach (var post in posts)
            {
                Assert.True(Solid(post.X, post.Y - 1, post.Z), $"{tier}: no deck under {post.X},{post.Y},{post.Z}");
                Assert.False(Solid(post.X, post.Y, post.Z) || Solid(post.X, post.Y + 1, post.Z), $"{tier}: no room at {post.X},{post.Y},{post.Z}");
                Assert.Contains(new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }, o =>
                    !Solid(post.X + o.Item1, post.Y, post.Z + o.Item2) && !Solid(post.X + o.Item1, post.Y + 1, post.Z + o.Item2)
                    && Solid(post.X + o.Item1, post.Y - 1, post.Z + o.Item2));
            }
        }
    }

    // ---------------- the robot ----------------

    private SvGameServer Aboard(string world, out SqliteWorldRepository repo, out PlayerSession pilot, Action<GameRules>? rules = null)
    {
        repo = new SqliteWorldRepository(new SaveGamePaths(_root, world));
        var config = new ServerConfig
        {
            WorldName = world,
            Seed = 7,
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
            PlaceSettlements = false,
            PlaceWrecks = false,
            World = new WorldDescription { SpaceStations = Frequency.Frequent, TerrainGeneration = WorldDescription.CurrentTerrainGeneration },
        };
        config.Rules.FreeSpaceFlight = true;
        rules?.Invoke(config.Rules);
        var server = new SvGameServer(config, _content, new LoopbackServerTransport(new LoopbackLink()), repo);
        server.Start();
        pilot = server.AddLocalPlayer("Justus");
        server.EnterSpace("Justus");
        var station = server.SpaceEntitiesFor("Justus").First(e => e.Kind == CombatEntityKind.SpaceStation && !DerelictPlacer.IsDerelictId(e.Id)); // an inhabited one
        server.ShipMove("Justus", station.Position.X, station.Position.Y, station.Position.Z - 8f);
        server.BoardStation("Justus", station.Id);
        Assert.True(server.InStation("Justus"));
        server.AddTrainingPostForTest(station.Id, pilot.State.Position);
        return server;
    }

    private static void Advance(SvGameServer server, double seconds)
    {
        for (double t = 0; t < seconds; t += Step)
        {
            server.Tick(Step);
        }
    }

    private static void Arm(PlayerSession p, CombatEntity robot)
    {
        p.State.SuitEnergy = 100f;
        p.State.Inventory.SetSlot(0, new ItemStack("laser_pistol", 1));
        p.State.SelectedHotbarSlot = 0;
        p.State.Position = robot.Position;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)] // Peaceful: hostile machines are off, the training robots are not hostile
    public void ATrainingRobot_AnswersAHitWithoutHurting_GoesDown_AndGetsUpAgain_LeavingNothing(bool peaceful)
    {
        var server = Aboard("tr_bout_" + peaceful, out var repo, out var p, rules =>
        {
            if (peaceful)
            {
                rules.PlanetEnemies = AlienActivity.Off;
            }
        });
        using (repo)
        {
            Advance(server, 1);
            var robot = server.TrainingGuardiansForTest[^1]; // the post this test added; the station may have its own room too
            Assert.False(robot.Hostile);
            Assert.Equal(0f, robot.DamagePerSecond);
            Assert.DoesNotContain(robot, server.PlanetEnemies); // nothing that looks for machines finds it
            Assert.Equal(GuardianPose.Normal, server.ToNetForTest(robot).Pose);
            Assert.Equal(EnemyCatalog.TrainingGuardian, server.ToNetForTest(robot).Variant);

            p.State.Health = 80f;
            Arm(p, robot);
            int items = p.State.Inventory.Slots.Where(s => s is not null && !s.IsEmpty).Sum(s => s!.Count);
            float full = robot.Hull;
            server.AttackEntity("Justus", robot.Id);
            Assert.True(robot.Hull < full);
            for (int i = 0; i < 40 && robot.DownUntil <= 0; i++)
            {
                Assert.Equal(GuardianPose.Training, server.ToNetForTest(robot).Pose);
                p.State.SuitEnergy = 100f;
                p.State.Position = robot.Position;
                Advance(server, 1);
                server.AttackEntity("Justus", robot.Id);
            }

            Assert.Equal(GuardianPose.PoweredDown, server.ToNetForTest(robot).Pose);
            Assert.True(p.State.Health >= 80f, "its shots never hurt");
            Assert.Equal(items, p.State.Inventory.Slots.Where(s => s is not null && !s.IsEmpty).Sum(s => s!.Count)); // no loot

            Advance(server, TrainingGuardianSystem.DownSeconds + 1);
            Assert.Contains(robot, server.TrainingGuardiansForTest);
            Assert.Equal(robot.HullMax, robot.Hull);
            Assert.Equal(GuardianPose.Training, server.ToNetForTest(robot).Pose); // up again, and at it again

            Advance(server, TrainingGuardianSystem.TrainingSeconds + 3);
            Assert.Equal(GuardianPose.Normal, server.ToNetForTest(robot).Pose);
        }
    }

    [Fact]
    public void ATrainingRobot_StandsAHitOfTheStrongestWeapon()
    {
        float strongest = _content.Items.Values.Max(i => i.Tool?.Damage ?? 0f);
        Assert.True(strongest > 0f);
        Assert.True(_content.Enemy(EnemyCatalog.TrainingGuardian).Tier(EnemyTiers.Normal).Hull > 2f * strongest, $"one or two hits of {strongest} and the bout is over");
    }

    [Fact]
    public void AHit_RousesTheRobotBesideIt_ButNotOneFarAway()
    {
        var server = Aboard("tr_pair", out var repo, out var p);
        using (repo)
        {
            string station = p.CurrentLocationId["station:".Length..];
            var at = p.State.Position;
            server.AddTrainingPostForTest(station, new Vector3f(at.X + 5f, at.Y, at.Z));
            server.AddTrainingPostForTest(station, new Vector3f(at.X + 40f, at.Y, at.Z));
            Advance(server, 1);
            var (hit, beside, far) = (server.TrainingGuardiansForTest[^3], server.TrainingGuardiansForTest[^2], server.TrainingGuardiansForTest[^1]);
            Arm(p, hit);
            server.AttackEntity("Justus", hit.Id);
            Assert.Equal(GuardianPose.Training, server.ToNetForTest(hit).Pose);
            Assert.Equal(GuardianPose.Training, server.ToNetForTest(beside).Pose);
            Assert.Equal(GuardianPose.Normal, server.ToNetForTest(far).Pose);
            Assert.Equal(beside.HullMax, beside.Hull);
        }
    }

    [Fact]
    public void ATrainingRobot_LeavesAVisitorAlone_AndCalmsDownWhenNobodyHitsIt()
    {
        var server = Aboard("tr_calm", out var repo, out var p);
        using (repo)
        {
            Advance(server, 1);
            var robot = server.TrainingGuardiansForTest[^1];
            var post = robot.Position;
            Advance(server, 5);
            Assert.Equal(post, robot.Position);
            Assert.Equal(GuardianPose.Normal, server.ToNetForTest(robot).Pose);

            Arm(p, robot);
            server.AttackEntity("Justus", robot.Id);
            Advance(server, TrainingGuardianSystem.TrainingSeconds + 4);
            Assert.Equal(GuardianPose.Normal, server.ToNetForTest(robot).Pose);
            Assert.Equal(robot.HullMax, robot.Hull);
            Assert.InRange(Math.Abs(robot.Position.X - post.X) + Math.Abs(robot.Position.Z - post.Z), 0f, 0.05f); // back at its post
        }
    }
}
