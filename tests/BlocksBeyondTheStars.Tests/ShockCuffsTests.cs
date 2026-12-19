// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Bio;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The shock cuffs (#4481): the first hit knocks a robber down for two seconds — he lies, does nothing, then gets up; a hit
/// while he lies arrests him (gone, nothing dropped, counted like a beaten robber). Animals and machines only take the
/// ordinary small hit. Every arena is a stone pad floating above the natural terrain, as in <see cref="GloveWeaponTests"/>.
/// </summary>
public sealed class ShockCuffsTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_cuffs_" + Guid.NewGuid().ToString("N"));
    private readonly GameContent _content = TestContent.Shared;
    private int _worlds;

    public void Dispose()
    {
        try
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
        }
        catch { /* best effort */ }
    }

    private SvGameServer Started(out SqliteWorldRepository repo, string planet = "rocky", long seed = 9)
    {
        string world = "cuffs_" + (++_worlds);
        repo = new SqliteWorldRepository(new SaveGamePaths(_root, world));
        var st = new LoopbackServerTransport(new LoopbackLink());
        var config = new ServerConfig
        {
            WorldName = world,
            Seed = seed,
            StartPlanet = planet,
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
            PlaceSettlements = false,
            PlaceWrecks = false,
            PlaceBanditCamps = false,
            ViewDistanceChunks = 1,
        };
        config.Rules.PlanetEnemies = AlienActivity.Off;
        config.Rules.Bandits = AlienActivity.Normal;
        var server = new SvGameServer(config, _content, st, repo);
        server.Start();
        return server;
    }

    /// <summary>A stone pad eight blocks above every natural top around the origin, the player on it at (0.5, feet, 0.5)
    /// with the cuffs in hand and a full suit battery.</summary>
    private (PlayerSession Player, int Feet) Pad(SvGameServer server, string name = "Mark")
    {
        var stone = _content.GetBlock("stone")!.NumericId;
        int top = int.MinValue;
        for (int x = -14; x <= 16; x += 2)
            for (int z = -8; z <= 8; z += 2)
            {
                top = System.Math.Max(top, SurfaceTopY(server, x, z));
            }

        int padY = top + 8;
        for (int x = -10; x <= 12; x++)
            for (int z = -4; z <= 4; z++)
            {
                server.World.SetBlock(new Vector3i(x, padY, z), stone);
                for (int y = padY + 1; y <= padY + 6; y++)
                {
                    server.World.SetBlock(new Vector3i(x, y, z), BlockId.Air);
                }
            }

        var p = server.AddLocalPlayer(name);
        p.State.AboardShip = false;
        var inv = p.State.Inventory;
        for (int i = 0; i < inv.SlotCount; i++)
        {
            inv.SetSlot(i, null);
        }

        p.State.Position = new Vector3f(0.5f, padY + 1, 0.5f);
        p.State.SuitEnergy = 100f;
        inv.SetSlot(0, new ItemStack("shock_cuffs", 1));
        p.State.SelectedHotbarSlot = 0;
        return (p, padY + 1);
    }

    private static int SurfaceTopY(SvGameServer server, int x, int z)
    {
        for (int y = 200; y > -200; y--)
        {
            if (!server.World.GetBlock(new Vector3i(x, y, z)).IsAir)
            {
                return y;
            }
        }

        return 0;
    }

    private static CombatEntity Robber(SvGameServer server, PlayerSession p, int feet)
    {
        server.SpawnBanditAtForTest(new Vector3f(2.5f, feet, 0.5f), p.State.PlayerId);
        return server.Bandits.Last();
    }

    private static int Count(PlayerSession p, string item) => p.State.Inventory.CountOf(item);

    // ---------------- the data ----------------

    [Fact]
    public void ShockCuffs_AreAnArrestingWeapon_AndTheBioLabKeepsTheRule()
    {
        var tool = _content.GetItem("shock_cuffs")!.Tool!;
        Assert.Equal(ToolKind.Weapon, tool.Kind);
        Assert.True(tool.Arrest);
        Assert.False(_content.GetItem("shock_gloves")!.Tool!.Arrest);
        Assert.True(ToolMods.Apply(tool, default).Arrest);
        Assert.Equal(2.0, ArrestRules.KnockDownSeconds);
    }

    // ---------------- knock-down and arrest ----------------

    [Fact]
    public void FirstHit_KnocksTheRobberDownForTwoSeconds_ThenHeGetsUp()
    {
        var server = Started(out var repo);
        using (repo)
        {
            var (p, feet) = Pad(server);
            var robber = Robber(server, p, feet);
            float hull = robber.Hull;

            server.AttackEntity(p.State.PlayerId, robber.Id);

            Assert.Contains(robber, server.Bandits);
            Assert.Equal(hull, robber.Hull); // the cuffs do not hurt him
            Assert.True(server.IsKnockedDownForTest(robber.Id));
            Assert.Equal(GuardianPose.KnockedDown, server.WirePoseForTest(robber.Id));

            var lyingAt = robber.Position;
            float health = p.State.Health;
            server.Tick(1.0);
            Assert.Equal(lyingAt.X, robber.Position.X, 3); // he lies where he fell
            Assert.Equal(lyingAt.Z, robber.Position.Z, 3);
            Assert.Equal(health, p.State.Health);          // and does not fight

            server.AdvanceUptimeForTest(1.1);
            Assert.False(server.IsKnockedDownForTest(robber.Id));
            Assert.NotEqual(GuardianPose.KnockedDown, server.WirePoseForTest(robber.Id));
        }
    }

    [Fact]
    public void HitWhileLying_ArrestsTheRobber_WhoDropsNothing()
    {
        var server = Started(out var repo);
        using (repo)
        {
            var (p, feet) = Pad(server);
            var robber = Robber(server, p, feet);

            server.AttackEntity(p.State.PlayerId, robber.Id);
            server.Tick(1.05); // past the cuffs' 1 s cooldown, still inside the 2 s knock-down
            Assert.True(server.IsKnockedDownForTest(robber.Id));
            server.AttackEntity(p.State.PlayerId, robber.Id);

            Assert.DoesNotContain(robber, server.Bandits);
            Assert.Equal(0, Count(p, "robber_cloth")); // an arrest is no loot
        }
    }

    [Fact]
    public void HitAfterHeGotUp_KnocksHimDownAgain_InsteadOfArresting()
    {
        var server = Started(out var repo);
        using (repo)
        {
            var (p, feet) = Pad(server);
            var robber = Robber(server, p, feet);

            server.AttackEntity(p.State.PlayerId, robber.Id);
            server.AdvanceUptimeForTest(2.1);
            Assert.False(server.IsKnockedDownForTest(robber.Id));
            robber.Position = new Vector3f(2.5f, feet, 0.5f);

            server.AttackEntity(p.State.PlayerId, robber.Id);
            Assert.Contains(robber, server.Bandits);
            Assert.True(server.IsKnockedDownForTest(robber.Id));
        }
    }

    [Fact]
    public void KnockDown_AnswersAPendingHoldUp()
    {
        var server = Started(out var repo);
        using (repo)
        {
            var (p, feet) = Pad(server);
            p.State.Inventory.SetSlot(1, new ItemStack("iron_ore", 100)); // something worth a hold-up
            var robber = Robber(server, p, feet);
            server.Tick(0.1);
            Assert.NotEqual(0, server.PendingBanditDemandIdForTest(p.State.PlayerId));

            server.AttackEntity(p.State.PlayerId, robber.Id);

            Assert.Equal(0, server.PendingBanditDemandIdForTest(p.State.PlayerId));
            Assert.Equal(100, Count(p, "iron_ore"));
        }
    }

    [Fact]
    public void ArrestingEveryCampGuard_ClearsTheCamp()
    {
        var server = Started(out var repo);
        using (repo)
        {
            var (p, feet) = Pad(server);
            string key = server.SpawnBanditCampForTest(new Vector3f(6.5f, feet, 0.5f), guards: 2);
            Assert.Equal(2, server.Bandits.Count);

            foreach (var guard in server.Bandits.ToList())
            {
                for (int i = 0; i < 6 && server.Bandits.Contains(guard); i++)
                {
                    p.State.Position = new Vector3f(guard.Position.X - 1.5f, guard.Position.Y, guard.Position.Z);
                    server.AttackEntity(p.State.PlayerId, guard.Id);
                    server.AdvanceUptimeForTest(1.05); // the cuffs' cooldown; still inside the knock-down
                }
            }

            Assert.Empty(server.Bandits);
            Assert.True(server.BanditCampClearedForTest(key));
        }
    }

    // ---------------- not for animals and machines ----------------

    [Fact]
    public void Cuffs_OnAMachine_AreAnOrdinarySmallHit()
    {
        var server = Started(out var repo);
        using (repo)
        {
            var (p, feet) = Pad(server);
            server.SpawnPlanetEnemyAtForTest(new Vector3f(2.5f, feet, 0.5f), CombatEntityKind.Creature, damagePerSecond: 20f);
            var robot = server.PlanetEnemies.Last();
            float hull = robot.Hull;

            server.AttackEntity(p.State.PlayerId, robot.Id);
            Assert.Equal(hull - 1f, robot.Hull, 3);
            Assert.NotEqual(GuardianPose.KnockedDown, server.WirePoseForTest(robot.Id));

            server.Tick(1.05);
            server.AttackEntity(p.State.PlayerId, robot.Id);
            Assert.Contains(robot, server.PlanetEnemies); // two hits arrest nothing
        }
    }

    [Fact]
    public void Cuffs_OnAnAnimal_NeverRemoveIt()
    {
        var server = Started(out var repo, planet: "jungle", seed: 4242); // the glove tests' animal world
        using (repo)
        {
            var (p, feet) = Pad(server);
            var species = server.SpeciesRoster
                .Where(sp => CreatureMotion.ClassOf(sp) == MotionClass.Walker && !CreatureMotion.IsGiant(sp)
                    && sp.BodyPlan == CreatureBodyPlan.Standard && !ArachnidRules.Lurks(sp))
                .OrderBy(sp => sp.Size)
                .First();
            string id = server.SpawnCreatureAtForTest(new Vector3f(2.5f, feet, 0.5f), species.Id);
            var c = server.Creatures.First(e => e.Id == id);
            c.HullMax = 200f;
            c.Hull = 200f;

            server.AttackEntity(p.State.PlayerId, c.Id);
            server.Tick(1.05);
            c.Position = new Vector3f(2.5f, feet, 0.5f);
            server.AttackEntity(p.State.PlayerId, c.Id);

            Assert.Contains(c, server.Creatures);
            Assert.True(c.Hull >= 198f);
        }
    }
}
