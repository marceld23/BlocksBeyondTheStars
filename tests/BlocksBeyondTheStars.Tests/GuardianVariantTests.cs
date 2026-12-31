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
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.State;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The Guardian robots' variants (#4373–#4375, after Justus' drawings): a plain robot carries the sword or the laser, the
/// laser robot shoots from a distance and cover still helps, the jetpack robot flies over a wall of three and is held by one
/// of four, and the core's guard has to be beaten before the core can be breached — once, also across a restart, and never
/// where hostile machines are off.
/// </summary>
public sealed class GuardianVariantTests : IDisposable
{
    private const double Step = 0.1;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_guardvar_" + Guid.NewGuid().ToString("N"));
    private readonly GameContent _content = TestContent.Shared;

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_root, recursive: true); } catch { /* best-effort temp cleanup */ }
    }

    private SvGameServer NewServer(string world, out SqliteWorldRepository repo, Action<GameRules>? rules = null)
    {
        repo = new SqliteWorldRepository(new SaveGamePaths(_root, world));
        var config = new ServerConfig
        {
            WorldName = world,
            Seed = 9,
            StartPlanet = "rocky",
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
            PlaceSettlements = false,
            PlaceWrecks = false,
            ViewDistanceChunks = 1,
        };
        config.Rules.CreatureAbundance = AlienActivity.Off;
        rules?.Invoke(config.Rules);
        var server = new SvGameServer(config, _content, new LoopbackServerTransport(new LoopbackLink()), repo);
        server.Start();
        return server;
    }

    /// <summary>A flat iron floor around the player with air above, and — with <paramref name="wallHeight"/> — a wall across it
    /// five cells west of the player. Returns the height a machine's feet have there; the player stands at its middle.</summary>
    private int Arena(SvGameServer server, PlayerSession pilot, int wallHeight = 0)
    {
        var iron = _content.GetBlock("iron_wall")!.NumericId;
        int px = (int)Math.Floor(pilot.State.Position.X), pz = (int)Math.Floor(pilot.State.Position.Z);
        int floor = (int)Math.Floor(pilot.State.Position.Y) + 20; // above the ground: nothing natural stands in it
        for (int x = px - 16; x <= px + 8; x++)
            for (int z = pz - 8; z <= pz + 8; z++)
            {
                server.World.SetBlock(new Vector3i(x, floor, z), iron);
                for (int y = floor + 1; y <= floor + 9; y++)
                {
                    bool wall = x == px - 5 && y <= floor + wallHeight;
                    server.World.SetBlock(new Vector3i(x, y, z), wall ? iron : BlockId.Air);
                }
            }

        pilot.State.AboardShip = false;
        pilot.State.Position = new Vector3f(px + 0.5f, floor + 1, pz + 0.5f);
        pilot.State.Health = 100f;
        return floor + 1;
    }

    private static Vector3f WestOf(PlayerSession pilot, float blocks)
        => new(pilot.State.Position.X - blocks, pilot.State.Position.Y, pilot.State.Position.Z);

    private static float FlatDistance(CombatEntity e, PlayerSession p)
    {
        float dx = e.Position.X - p.State.Position.X, dz = e.Position.Z - p.State.Position.Z;
        return (float)Math.Sqrt((dx * dx) + (dz * dz));
    }

    private static void Clear(SvGameServer server)
    {
        foreach (var e in server.PlanetEnemies.ToArray())
        {
            server.RemoveMachineForTest(e);
        }
    }

    private static void Advance(SvGameServer server, double seconds, Action? each = null)
    {
        for (double t = 0; t < seconds; t += Step)
        {
            server.TickEnemiesForTest(Step);
            each?.Invoke();
        }
    }

    // ---------------- #4373: the sword or the laser ----------------

    [Fact]
    public void APlainRobot_CarriesTheSwordOrTheLaser_AboutAThirdTheLaser_AndItsIdDecides()
    {
        var server = NewServer("gv_weapon", out var repo);
        using (repo)
        {
            int lasers = 0;
            const int count = 600;
            for (int i = 0; i < count; i++)
            {
                var robot = server.NewGuardianRobotForTest(new Vector3f(0f, 60f, 0f));
                bool laser = SvGameServer.CarriesGuardianLaser(robot.Id);
                lasers += laser ? 1 : 0;

                string key = laser ? EnemyCatalog.GuardianLaser : EnemyCatalog.GuardianRobot;
                var tier = _content.Enemy(key).Tier(EnemyTiers.Normal);
                Assert.Equal(key, robot.EnemyKey);
                Assert.Equal(tier.Hull, robot.HullMax);
                Assert.Equal(tier.DamagePerSecond, robot.DamagePerSecond);
                Assert.Equal(CombatEntityKind.Creature, robot.Kind); // an older client draws the plain robot
                Assert.Equal(laser ? EnemyCatalog.GuardianLaser : string.Empty, server.ToNetForTest(robot).Variant);
            }

            Assert.InRange(lasers / (double)count, 0.25, 0.42);
        }
    }

    [Fact]
    public void ALaserRobot_HitsFromItsReach_AndKeepsItsDistance_ASwordRobotComesClose()
    {
        var server = NewServer("gv_reach", out var repo);
        using (repo)
        {
            var p = server.AddLocalPlayer("Justus");
            Arena(server, p);
            var shooter = server.SpawnGuardianForTest(EnemyCatalog.GuardianLaser, WestOf(p, 9.5f));
            Advance(server, 0.5);
            Assert.True(p.State.Health < 100f, "a laser robot 9 blocks away hits");

            Advance(server, 6, () => p.State.Health = 100f);
            Assert.InRange(FlatDistance(shooter, p), 3f, 7f); // it stops some way off …

            Clear(server);
            var sword = server.SpawnGuardianForTest(EnemyCatalog.GuardianRobot, WestOf(p, 9.5f));
            p.State.Health = 100f;
            Advance(server, 0.5);
            Assert.Equal(100f, p.State.Health); // … the sword does nothing from there
            Advance(server, 10, () => p.State.Health = 100f);
            Assert.True(FlatDistance(sword, p) < 3f, "a sword robot walks right up");
        }
    }

    [Fact]
    public void AWallBetween_KeepsTheLaserOff()
    {
        var server = NewServer("gv_cover", out var repo);
        using (repo)
        {
            var p = server.AddLocalPlayer("Justus");
            Arena(server, p, wallHeight: 5);
            server.SpawnGuardianForTest(EnemyCatalog.GuardianLaser, WestOf(p, 8f));
            Advance(server, 3);
            Assert.Equal(100f, p.State.Health);
        }
    }

    // ---------------- #4374: the jetpack ----------------

    [Theory]
    [InlineData(3, true)]
    [InlineData(4, false)]
    public void AJetpackRobot_FliesOverAWallOfThree_AndIsHeldByOneOfFour(int wallHeight, bool crosses)
    {
        var server = NewServer("gv_jet_" + wallHeight, out var repo);
        using (repo)
        {
            var p = server.AddLocalPlayer("Justus");
            int feet = Arena(server, p, wallHeight);
            p.State.Position = new Vector3f(p.State.Position.X - 4.8f, feet + wallHeight, p.State.Position.Z); // on the wall: it sees him
            float wall = p.State.Position.X;
            var jet = server.SpawnGuardianForTest(EnemyCatalog.GuardianJetpack, new Vector3f(wall - 8f, feet, p.State.Position.Z));
            bool flew = false, over = false;
            Advance(server, 25, () =>
            {
                p.State.Health = 100f;
                flew |= server.ToNetForTest(jet).Pose == GuardianPose.Flying;
                over |= jet.Position.X > wall + 1f && Math.Abs(jet.Position.Z - p.State.Position.Z) < 8f;
                var at = jet.Position;
                Assert.True(server.World.GetBlock(new Vector3i((int)Math.Floor(at.X), (int)Math.Floor(at.Y), (int)Math.Floor(at.Z))).IsAir, $"inside a block at {at}");
            });

            Assert.True(flew, "it takes off while it hunts");
            Assert.Equal(crosses, over);

            // Nobody left to hunt: it lands again.
            p.State.GodMode = true;
            Advance(server, 3);
            Assert.Equal(0f, jet.Lift);
            Assert.Equal(GuardianPose.Normal, server.ToNetForTest(jet).Pose);
        }
    }

    [Fact]
    public void UnderALowRoof_AJetpackRobotStaysOnItsFeet()
    {
        var server = NewServer("gv_jet_roof", out var repo);
        using (repo)
        {
            var p = server.AddLocalPlayer("Justus");
            int feet = Arena(server, p);
            var iron = _content.GetBlock("iron_wall")!.NumericId;
            int px = (int)Math.Floor(p.State.Position.X), pz = (int)Math.Floor(p.State.Position.Z);
            for (int x = px - 16; x <= px + 8; x++)
                for (int z = pz - 8; z <= pz + 8; z++)
                {
                    server.World.SetBlock(new Vector3i(x, feet + 3, z), iron);
                }

            var jet = server.SpawnGuardianForTest(EnemyCatalog.GuardianJetpack, WestOf(p, 9f));
            Advance(server, 5, () =>
            {
                p.State.Health = 100f;
                Assert.Equal(0f, jet.Lift);
            });
        }
    }

    [Fact]
    public void AwayFromAGiantWreck_NoJetpackRobotEverComes()
    {
        var server = NewServer("gv_jet_rare", out var repo, rules => rules.PlanetEnemies = AlienActivity.Extreme);
        using (repo)
        {
            var p = server.AddLocalPlayer("Justus");
            p.State.AboardShip = false;
            Assert.False(server.NearGiantWreckForTest(p.State.Position));
            for (int i = 0; i < 400; i++)
            {
                server.TickEnemiesForTest(1.0);
                p.State.Health = 100f;
                Assert.DoesNotContain(server.PlanetEnemies, e => e.EnemyKey == EnemyCatalog.GuardianJetpack);
                if (server.PlanetEnemies.Count > 3)
                {
                    Clear(server); // room for the next ones
                }
            }
        }
    }

    // ---------------- #4375: the core's guard ----------------

    private static PlayerSession AtTheCore(SvGameServer server, out Vector3i center)
    {
        var p = server.AddLocalPlayer("Pilot");
        server.BeginStoryForTest(); // #4830
        for (int i = 0; i < 300 && !server.IsGuardianSystemRevealedForTest; i++)
        {
            server.RecordStoryMilestoneForTest();
        }

        center = server.LoadGuardianCoreForTest();
        p.CurrentLocationId = SvGameServer.GuardianCoreBodyId;
        p.State.AboardShip = false;
        p.State.GodMode = true; // these tests count guards, they do not survive them
        p.State.Position = new Vector3f(center.X + 0.5f, center.Y - 1, center.Z + 2.5f);
        return p;
    }

    private static void Hack(SvGameServer server)
    {
        for (int i = 0; i < 40 && !server.IsCoreHackedForTest; i++)
        {
            server.CoreHackTickForTest("Pilot");
        }
    }

    private static CombatEntity[] Guards(SvGameServer server)
        => server.PlanetEnemies.Where(e => e.EnemyKey == EnemyCatalog.CoreGuard).ToArray();

    [Fact]
    public void TheCoresGuard_TakesItsPosts_AndNobodyBreachesTheCoreBeforeTheChambersTwoAreBeaten()
    {
        var server = NewServer("gv_core", out var repo);
        using (repo)
        {
            var p = AtTheCore(server, out var center);
            server.TickCoreGuardForTest();
            var guards = Guards(server);
            Assert.InRange(guards.Length, 2, 4); // the shaft's two stay away where the ground is under water
            Assert.True(server.CoreChamberGuardedForTest);
            var chamber = guards.Where(g => Math.Abs(g.Position.Y - center.Y) < 3f).ToArray();
            Assert.Equal(2, chamber.Length);
            Assert.All(guards, g => Assert.NotNull(g.Post));

            Hack(server);
            Assert.False(server.IsCoreHackedForTest);

            server.RemoveMachineForTest(chamber[0]);
            server.TickCoreGuardForTest();
            Assert.True(server.CoreChamberGuardedForTest);
            server.RemoveMachineForTest(chamber[1]);
            server.TickCoreGuardForTest();
            server.TickCoreGuardForTest();
            Assert.False(server.CoreChamberGuardedForTest);
            Assert.DoesNotContain(Guards(server), g => Math.Abs(g.Position.Y - center.Y) < 3f); // beaten ones do not come back

            Hack(server);
            Assert.True(server.IsCoreHackedForTest);
            Assert.NotNull(p);
        }
    }

    [Fact]
    public void BeatenGuards_StayBeatenAcrossARestart()
    {
        var first = NewServer("gv_core_save", out var repo);
        using (repo)
        {
            AtTheCore(first, out _);
            first.TickCoreGuardForTest();
            Assert.True(first.CoreChamberGuardedForTest);
            foreach (var g in Guards(first))
            {
                first.RemoveMachineForTest(g);
            }

            first.TickCoreGuardForTest();
            first.Stop();
            repo.Flush();
        }

        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        var second = NewServer("gv_core_save", out var repo2);
        using (repo2)
        {
            AtTheCore(second, out _);
            second.TickCoreGuardForTest();
            Assert.False(second.CoreChamberGuardedForTest);
        }
    }

    [Fact]
    public void WithHostileMachinesOff_TheCoreHasNoGuard_AndOpens()
    {
        var server = NewServer("gv_core_peace", out var repo, rules => rules.PlanetEnemies = AlienActivity.Off);
        using (repo)
        {
            AtTheCore(server, out _);
            server.TickCoreGuardForTest();
            Assert.Empty(Guards(server));
            Hack(server);
            Assert.True(server.IsCoreHackedForTest);
        }
    }

    [Fact]
    public void AGuard_LeavesAFarAwayPlayerAlone_AndWalksBackToItsPost()
    {
        var server = NewServer("gv_post", out var repo);
        using (repo)
        {
            var p = server.AddLocalPlayer("Justus");
            Arena(server, p);
            var guard = server.SpawnGuardianForTest(EnemyCatalog.CoreGuard, WestOf(p, 9f));
            guard.Post = guard.Position;
            Advance(server, 3, () => p.State.Health = 100f);
            Assert.True(FlatDistance(guard, p) < 8.5f, "a player near the post is fought");

            p.State.Position = new Vector3f(p.State.Position.X + 7f, p.State.Position.Y, p.State.Position.Z); // 16 from the post
            Advance(server, 10);
            Assert.InRange(Math.Sqrt(guard.Position.DistanceSquared(guard.Post!.Value)), 0, 1.2);
        }
    }
}
