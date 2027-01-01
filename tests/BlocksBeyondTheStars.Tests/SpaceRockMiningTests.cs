// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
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

/// <summary>#4921 — mining rocks in space: hull, loot and range over the radius, the crater, what counts, two pilots on one rock.</summary>
public sealed class SpaceRockMiningTests : IDisposable
{
    private const string Laser = "ship_laser_basic"; // 14 damage every 0.6 s
    private static readonly Vector3f Spot = new(0f, 300f, 0f); // far above everything a launch puts out

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_rocks_" + Guid.NewGuid().ToString("N"));
    private readonly GameContent _content = TestContent.Shared;
    private readonly RecordingTransport _transport = new();
    private readonly SqliteWorldRepository _repo;
    private readonly SvGameServer _server;

    public SpaceRockMiningTests()
    {
        _repo = new SqliteWorldRepository(new SaveGamePaths(_root, "rocks"));
        var config = new ServerConfig { WorldName = "rocks", Seed = 1, AutoSaveIntervalMinutes = 9999, PlaceStarterShip = false }.Lean();
        config.Rules.FreeSpaceFlight = true;
        config.Rules.AsteroidDestruction = AsteroidDestructionMode.MiningOnly;
        _server = new SvGameServer(config, _content, _transport, _repo);
        _server.Start();
    }

    public void Dispose()
    {
        _transport.Dispose();
        _repo.Dispose();
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // best effort
        }
    }

    private PlayerSession Launch(string name, bool tractor = false, bool keepsRocks = true)
    {
        var pilot = _server.AddLocalPlayer(name);
        if (keepsRocks)
        {
            pilot.ClientFeatures.Add(ClientFeatures.Rocks1);
        }

        if (!_server.Ship.Modules.Contains("asteroid_breaker"))
        {
            _server.Ship.Modules.Add("asteroid_breaker");
        }

        if (!tractor)
        {
            _server.Ship.Modules.Remove("tractor_beam"); // the ore goes straight into the hold
        }

        _server.EnterSpace(name);
        return pilot;
    }

    private CombatEntity Rock(string pilot, int radius, string family = AsteroidRocks.Stony)
    {
        string id = _server.SpawnAsteroidForTest(pilot, Spot, radius, family);
        return _server.SpaceEntitiesFor(pilot).First(e => e.Id == id);
    }

    private bool Exists(string pilot, CombatEntity rock) => _server.SpaceEntitiesFor(pilot).Any(e => e.Id == rock.Id);

    /// <summary>Everything of an item a pilot's shots have brought: in the bag, the hold or afloat.</summary>
    private int Brought(PlayerSession pilot, string item)
        => pilot.State.Inventory.CountOf(item) + _server.Ship.Cargo.CountOf(item)
            + _server.SpaceEntitiesFor(pilot.State.PlayerId).Where(e => e.Kind == CombatEntityKind.ResourceDrop)
                .Sum(e => e.Loot.Where(l => l.Item == item).Sum(l => l.Count));

    /// <summary>Holds the trigger until the rock is gone; the seconds it took.</summary>
    private double ShootDown(string pilot, CombatEntity rock, string weapon, double cooldown)
    {
        double seconds = 0;
        for (int i = 0; i < 400 && Exists(pilot, rock); i++)
        {
            _server.FireWeapon(pilot, weapon, rock.Id);
            _server.TickForTest(cooldown);
            seconds += cooldown;
        }

        Assert.False(Exists(pilot, rock), "the rock should be gone");
        return seconds;
    }

    [Theory]
    [InlineData(1, 7, 8)]
    [InlineData(2, 33, 33)]
    [InlineData(3, 123, 123)]
    [InlineData(5, 515, 315)]
    [InlineData(7, 1419, 567)]
    [InlineData(10, 4169, 1080)]
    public void Hull_IsTheBlockCountOfASmallRock_AndTheSurfaceOfABigOne(int radius, int cells, int hull)
        => Assert.Equal(hull, AsteroidRocks.Hull(radius, cells));

    [Fact]
    public void Loot_OfASmallRock_IsWhatItAlwaysWas()
    {
        static string Of(string family, int radius) => string.Join("+", AsteroidRocks.Loot(family, radius).Select(l => l.Count + " " + l.Item));
        Assert.Equal("4 iron_ore", Of(AsteroidRocks.Stony, 2));
        Assert.Equal("7 iron_ore", Of(AsteroidRocks.Stony, 3));
        Assert.Equal("5 iron_ore+2 titanium_ore", Of(AsteroidRocks.Metallic, 1));
        Assert.Equal("8 iron_ore+4 titanium_ore", Of(AsteroidRocks.Metallic, 3));
        Assert.Equal("10 ice", Of(AsteroidRocks.Icy, 3));
        Assert.Equal("5 crystal", Of(AsteroidRocks.Crystalline, 3));
    }

    [Theory]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(7)]
    [InlineData(10)]
    public void Loot_OfABigRock_PaysAtLeastAsMuchPerHullPointAsARadius3Rock(int radius)
    {
        double PerHull(int r) => AsteroidRocks.Loot(AsteroidRocks.Stony, r)[0].Count / (double)AsteroidRocks.Hull(r, 123);
        Assert.InRange(PerHull(radius) / PerHull(3), 0.95, 1.1);
    }

    [Theory]
    [InlineData(5, 12, 15)]
    [InlineData(7, 23, 26)]
    public void TheStarterLaser_TakesABigRockApart_InTheTimeItsSurfaceSays(int radius, double min, double max)
    {
        var pilot = Launch("Pilot");
        var rock = Rock("Pilot", radius);
        _server.ShipMove("Pilot", Spot.X + 25f, Spot.Y, Spot.Z);

        double seconds = ShootDown("Pilot", rock, Laser, 0.6);

        Assert.InRange(seconds, min, max);
        int iron = AsteroidRocks.Loot(AsteroidRocks.Stony, radius)[0].Count;
        Assert.Equal(iron, Brought(pilot, "iron_ore"));
    }

    [Fact]
    public void TheAsteroidBreaker_DoesSixtyASecondToARock()
    {
        Launch("Pilot");
        var rock = Rock("Pilot", 7);
        _server.ShipMove("Pilot", Spot.X + 25f, Spot.Y, Spot.Z);
        float before = rock.Hull;
        _server.FireWeapon("Pilot", "asteroid_breaker", rock.Id);

        var stats = _content.GetShipModule("asteroid_breaker")!.Stats;
        Assert.Equal(90f, before - rock.Hull, 1);
        Assert.Equal(60.0, 90.0 / stats["weapon_cooldown"], 1);
        Assert.Equal(25.0, stats["weapon_damage"]); // ships and everything else
    }

    [Fact]
    public void ABigRock_PaysInParts_AtTheCrater()
    {
        var pilot = Launch("Pilot", tractor: true);
        var rock = Rock("Pilot", 7);
        _server.ShipMove("Pilot", Spot.X + 40f, Spot.Y, Spot.Z);
        var drops = new List<CombatEntity>();
        var hullAtDrop = new List<float>();
        for (int i = 0; i < 200 && Exists("Pilot", rock); i++)
        {
            _server.FireWeapon("Pilot", Laser, rock.Id, -1f, 0f, 0f);
            foreach (var d in _server.SpaceEntitiesFor("Pilot").Where(e => e.Kind == CombatEntityKind.ResourceDrop && !drops.Contains(e)))
            {
                drops.Add(d);
                hullAtDrop.Add(rock.Hull / rock.HullMax);
            }

            _server.TickForTest(0.6);
        }

        Assert.InRange(hullAtDrop.Distinct().Count(), 3, 4); // a quarter of plain stone pays with the next one
        Assert.InRange(hullAtDrop[0], 0.70f, 0.75f);
        Assert.True(drops[0].Position.X > Spot.X + 3f, "the first ore comes out on the side that is shot at");
    }

    [Fact]
    public void AShot_BitesACrater_WhereTheNosePoints_AndIsOneMessage()
    {
        var pilot = Launch("Pilot");
        var old = Launch("Veteran", keepsRocks: false);
        var rock = Rock("Pilot", 7);
        _server.ShipMove("Pilot", Spot.X + 40f, Spot.Y, Spot.Z);
        _transport.Sent.Clear();

        _server.FireWeapon("Pilot", "asteroid_breaker", rock.Id, -40f, 4f, 0f); // four blocks above the middle

        var hit = Assert.Single(_transport.To<StructureBlockChanged>(pilot));
        int gone = 1 + hit.MoreX!.Length;
        Assert.InRange(gone, 100, 400);
        var single = _transport.To<StructureBlockChanged>(old);
        Assert.Equal(gone, single.Count); // a client from before gets what it knows
        Assert.All(single, m => Assert.Null(m.MoreX));
        Assert.True(single.All(m => m.X >= 0), "nothing of the far half is touched");
        Assert.True(single.Average(m => m.Y) > 1, "the crater is where the nose points, not in the middle");
    }

    [Theory]
    [InlineData(3)]
    [InlineData(7)]
    [InlineData(10)]
    public void TheLaserReaches_ToTheSurface(int radius)
    {
        Launch("Pilot");
        var rock = Rock("Pilot", radius);
        float range = (float)_content.GetShipModule(Laser)!.Stats["weapon_range"];
        int surface = Enumerable.Range(0, radius + 1).Last(x => _server.StructureCellForTest(rock.Id, x, 0, 0) != 0);

        _server.ShipMove("Pilot", Spot.X + surface + 0.5f + range + 2f, Spot.Y, Spot.Z);
        _server.FireWeapon("Pilot", Laser, rock.Id);
        Assert.Equal(rock.HullMax, rock.Hull); // two units too far

        _server.ShipMove("Pilot", Spot.X + surface + 0.5f + range - 1f, Spot.Y, Spot.Z);
        _server.FireWeapon("Pilot", Laser, rock.Id);
        Assert.True(rock.Hull < rock.HullMax, "the surface is in reach");
    }

    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    public void OreFromSpace_CountsAsMined(int radius)
    {
        var pilot = Launch("Pilot");
        var rock = Rock("Pilot", radius);
        _server.ShipMove("Pilot", Spot.X + 20f, Spot.Y, Spot.Z);
        int before = pilot.State.AchievementCounters.GetValueOrDefault(AchievementCounters.MineAny);

        ShootDown("Pilot", rock, Laser, 0.6);

        int iron = AsteroidRocks.Loot(AsteroidRocks.Stony, radius)[0].Count;
        Assert.Equal(iron, pilot.State.AchievementCounters.GetValueOrDefault(AchievementCounters.MineAny) - before);
    }

    [Fact]
    public void LaserAndHand_OnOneRock_BringItsOreOnce()
    {
        var pilot = Launch("Pilot");
        var rock = Rock("Pilot", 4);
        _server.ShipMove("Pilot", Spot.X + 20f, Spot.Y, Spot.Z);
        for (int i = 0; i < 10; i++)
        {
            _server.FireWeapon("Pilot", Laser, rock.Id);
            _server.TickForTest(0.6);
        }

        float shot = rock.Hull;
        int blocks = _server.StructureBlockCountForTest(rock.Id);
        pilot.State.InEva = true;
        pilot.State.SelectedHotbarSlot = 0;
        pilot.State.Inventory.SetSlot(0, new ItemStack("titanium_drill", 1));
        for (int k = 0; k < 40; k++)
        {
            MineAnyBlock(rock.Id, 4);
        }

        Assert.True(_server.StructureBlockCountForTest(rock.Id) < blocks);
        Assert.True(rock.Hull < shot, "a block mined by hand takes its share of the hull");
        Assert.Equal(AsteroidRocks.Hull(4, 0), rock.HullMax);
        pilot.State.InEva = false;
        ShootDown("Pilot", rock, Laser, 0.6);

        Assert.Equal(AsteroidRocks.Loot(AsteroidRocks.Stony, 4)[0].Count, Brought(pilot, "iron_ore"));
    }

    private void MineAnyBlock(string rockId, int radius)
    {
        for (int x = -radius; x <= radius; x++)
        {
            for (int y = -radius; y <= radius; y++)
            {
                for (int z = -radius; z <= radius; z++)
                {
                    if (_server.StructureCellForTest(rockId, x, y, z) != 0)
                    {
                        for (int hit = 0; hit < 8 && _server.StructureCellForTest(rockId, x, y, z) != 0; hit++)
                        {
                            _server.HandleStructureEditForTest("Pilot", new StructureEditIntent { StructureId = rockId, X = x, Y = y, Z = z, Mine = true });
                        }

                        return;
                    }
                }
            }
        }
    }

    /// <summary>#2427: one of two pilots could not move any more after both shot at the same rock.</summary>
    [Theory]
    [InlineData(2)]
    [InlineData(7)]
    public void TwoPilots_OnOneRock_BothGoOnFlyingAndMining(int radius)
    {
        var ada = Launch("Ada");
        var ben = Launch("Ben");
        Assert.Equal(_server.SpaceInstanceIdForTest("Ada"), _server.SpaceInstanceIdForTest("Ben"));
        var rock = Rock("Ada", radius);
        _server.ShipMove("Ada", Spot.X + 20f, Spot.Y, Spot.Z);
        _server.ShipMove("Ben", Spot.X - 20f, Spot.Y, Spot.Z);

        int shots = 0;
        for (; shots < 400 && Exists("Ada", rock); shots++)
        {
            _server.FireWeapon("Ada", Laser, rock.Id, -1f, 0f, 0f);
            _server.FireWeapon("Ben", Laser, rock.Id, 1f, 0f, 0f); // the last round: at a rock that is gone already
            _server.TickForTest(0.6);
        }

        _server.FireWeapon("Ben", Laser, rock.Id, 1f, 0f, 0f);
        Assert.False(Exists("Ben", rock));
        Assert.Equal(AsteroidRocks.Loot(AsteroidRocks.Stony, radius)[0].Count, Brought(ada, "iron_ore") + ben.State.Inventory.CountOf("iron_ore"));
        Assert.InRange(shots * 2 * 14, rock.HullMax, rock.HullMax + 28);

        foreach (var (pilot, x) in new[] { (ada, 60f), (ben, -60f) })
        {
            string id = pilot.State.PlayerId;
            Assert.True(_server.InSpace(id));
            Assert.Empty(_transport.To<SpaceClosed>(pilot));
            Assert.Contains(_transport.To<SpaceEntityDestroyed>(pilot), m => m.Id == rock.Id);
            _server.ShipMove(id, Spot.X + x, Spot.Y, Spot.Z);
            _server.TickForTest(0.6);
        }

        // Each still sees the other move, and the next rock falls to both.
        var seenByAda = _transport.To<SpaceState>(ada).Last().Players.Single(p => p.PlayerId == ben.State.PlayerId);
        Assert.Equal(Spot.X - 60f, seenByAda.X, 1);
        var next = Rock("Ada", 2);
        _server.ShipMove("Ben", Spot.X - 20f, Spot.Y, Spot.Z);
        _server.FireWeapon("Ben", Laser, next.Id, 1f, 0f, 0f);
        Assert.True(next.Hull < next.HullMax);
    }

    [Fact]
    public void AStateUpdate_LeavesOutTheRocksThatDidNotChange()
    {
        var pilot = Launch("Pilot");
        var old = Launch("Veteran", keepsRocks: false);
        var rock = Rock("Pilot", 5);
        _server.ShipMove("Pilot", Spot.X + 20f, Spot.Y, Spot.Z);
        _server.FireWeapon("Pilot", Laser, rock.Id); // tells everyone the state
        _transport.Sent.Clear();
        _server.TickForTest(0.6);
        _server.FireWeapon("Pilot", Laser, rock.Id);

        var state = _transport.To<SpaceState>(pilot).Last();
        Assert.True(state.RocksKept);
        Assert.Equal(rock.Id, Assert.Single(state.Entities, e => e.Kind == "Asteroid").Id);
        var whole = _transport.To<SpaceState>(old).Last();
        Assert.False(whole.RocksKept);
        Assert.Equal(_server.SpaceEntitiesFor("Pilot").Count, whole.Entities.Length);

        ShootDown("Pilot", rock, Laser, 0.6);
        Assert.Contains(_transport.To<SpaceState>(pilot), s => s.RocksGone is { } gone && gone.Contains(rock.Id));
    }
}
