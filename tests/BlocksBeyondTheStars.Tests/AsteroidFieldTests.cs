// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Diagnostics;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using Xunit.Abstractions;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>#4922 — the asteroid field of a star system on a real server: its rocks, what is mined, two pilots, a restart,
/// growing back, the world option and what it costs.</summary>
public sealed class AsteroidFieldTests : IDisposable
{
    private const string Breaker = "asteroid_breaker";
    private static readonly DateTime Noon = new(2027, 1, 2, 12, 0, 0, DateTimeKind.Utc);

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_field_" + Guid.NewGuid().ToString("N"));
    private readonly ITestOutputHelper _output;
    private RecordingTransport _transport = new();
    private SqliteWorldRepository _repo = null!;
    private SvGameServer _server = null!;

    public AsteroidFieldTests(ITestOutputHelper output) => _output = output;

    public void Dispose()
    {
        _transport.Dispose();
        _repo?.Dispose();
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // best effort
        }
    }

    private void Open(Frequency fields = Frequency.Normal, bool combat = false)
    {
        _transport = new RecordingTransport();
        _repo = new SqliteWorldRepository(new SaveGamePaths(_root, "field"));
        var config = new ServerConfig { WorldName = "field", Seed = 11, AutoSaveIntervalMinutes = 9999, PlaceStarterShip = false }.Lean();
        config.Rules.FreeSpaceFlight = true;
        config.Rules.AsteroidDestruction = AsteroidDestructionMode.MiningOnly;
        config.Rules.SpaceCombat = combat ? config.Rules.SpaceCombat : SpaceCombatMode.Off;
        config.World.AsteroidFields = fields;
        _server = new SvGameServer(config, TestContent.Shared, _transport, _repo);
        _server.Start();
        _server.SetWallClockForTest(Noon);
    }

    private void Restart()
    {
        _server.SaveNow();
        _repo.Dispose();
        _transport.Dispose();
        Open();
    }

    private StarSystem HomeSystem => _server.Galaxy.Systems.First(s => s.Bodies.Any(b => b.Id == _server.ActiveLocationId));

    private AsteroidFieldSite Site => _server.AsteroidFieldForTest(HomeSystem.Id)!;

    private PlayerSession Launch(string name, string? from = null, bool keepsRocks = true)
    {
        var pilot = _server.AddLocalPlayer(name);
        if (keepsRocks)
        {
            pilot.ClientFeatures.Add(ClientFeatures.Rocks1);
        }

        if (!_server.Ship.Modules.Contains(Breaker))
        {
            _server.Ship.Modules.Add(Breaker);
        }

        _server.Ship.Modules.Remove("tractor_beam");
        if (from is not null && pilot.CurrentLocationId != from)
        {
            _server.Travel(name, from);
            Assert.Equal(from, pilot.CurrentLocationId);
        }

        _server.EnterSpace(name);
        return pilot;
    }

    private List<CombatEntity> Rocks(string pilot)
        => _server.SpaceEntitiesFor(pilot).Where(e => e.Id.StartsWith(AsteroidFieldRules.RockIdPrefix, StringComparison.Ordinal)).ToList();

    private CombatEntity? Rock(string pilot, string id) => _server.SpaceEntitiesFor(pilot).FirstOrDefault(e => e.Id == id);

    /// <summary>A rock of this family and size, by its number in the field.</summary>
    private CombatEntity Find(string pilot, string family, int radius, out RockRecipe recipe)
    {
        uint seed = ((IAsteroidFieldHost)_server).FieldSeed(Site.Key);
        var recipes = AsteroidFieldRules.Rocks(seed, 90);
        var rock = Rocks(pilot).First(r => recipes[Number(r.Id)] is var q && q.Family == family && q.Radius == radius);
        recipe = recipes[Number(rock.Id)];
        return rock;
    }

    private static int Number(string id) => int.Parse(id.Substring(id.LastIndexOf(':') + 1), System.Globalization.CultureInfo.InvariantCulture);

    private void Shoot(string pilot, string id, int shots)
    {
        for (int i = 0; i < shots && Rock(pilot, id) is { } rock; i++)
        {
            _server.ShipMove(pilot, rock.Position.X + rock.BodyRadius + 15f, rock.Position.Y, rock.Position.Z);
            _server.FireWeapon(pilot, Breaker, id, -1f, 0f, 0f);
            _server.TickForTest(1.5);
        }
    }

    private int Brought(PlayerSession pilot, string item) => pilot.State.Inventory.CountOf(item) + _server.Ship.Cargo.CountOf(item);

    private List<Vector3i> CellsOf(string id, int radius)
    {
        var cells = new List<Vector3i>();
        for (int x = -radius; x <= radius; x++)
        {
            for (int y = -radius; y <= radius; y++)
            {
                for (int z = -radius; z <= radius; z++)
                {
                    if (_server.StructureCellForTest(id, x, y, z) != 0)
                    {
                        cells.Add(new Vector3i(x, y, z));
                    }
                }
            }
        }

        return cells;
    }

    // ---------------------------------------------------------------- where and what

    [Fact]
    public void AFlight_HasTheSystemsField_AtTheSamePlaceFromEveryWorld_AndTheThreeRocksAtTheStart()
    {
        Open();
        Launch("Ada");
        var anchor = _server.Galaxy.FindBody(_server.ActiveLocationId)!;
        var near = Rocks("Ada");
        Assert.InRange(near.Count, 75, 90);
        Assert.Equal(3, _server.SpaceEntitiesFor("Ada").Count(e => e.Kind == CombatEntityKind.Asteroid && !e.Id.StartsWith("rock:", StringComparison.Ordinal)
            && Math.Sqrt((e.Position.X * e.Position.X) + (e.Position.Z * e.Position.Z)) <= 65));

        var other = HomeSystem.Bodies.First(b => b.Id != anchor.Id && b.Kind is CelestialKind.Planet or CelestialKind.Moon && !string.IsNullOrEmpty(b.PlanetType));
        Launch("Bea", other.Id);
        var far = Rocks("Bea").ToDictionary(r => r.Id);
        const float Scale = SystemBodyLayout.FlightViewScale;
        foreach (var rock in near.Where(r => far.ContainsKey(r.Id)))
        {
            var twin = far[rock.Id];
            Assert.Equal(rock.HullMax, twin.HullMax);
            Assert.Equal(rock.Position.X + (anchor.SystemX * Scale), twin.Position.X + (other.SystemX * Scale), 1);
            Assert.Equal(rock.Position.Z + (anchor.SystemZ * Scale), twin.Position.Z + (other.SystemZ * Scale), 1);
        }

        Assert.Equal(near.Count, far.Count);
    }

    [Fact]
    public void OnlyTheFieldsOwnAsteroid_IsCalledAField_AndAFlightFromItHasNoOtherRocks()
    {
        Open();
        var ada = Launch("Ada");
        _transport.Sent.Clear();
        _server.SendStarMapForTest("Ada");
        var bodies = _transport.To<StarMapData>(ada).Last().Systems.SelectMany(s => s.Bodies).ToList();
        foreach (var system in _server.Galaxy.Systems.Where(s => bodies.Any(b => b.Id.StartsWith(s.Id + "-", StringComparison.Ordinal))))
        {
            var site = _server.AsteroidFieldForTest(system.Id);
            Assert.All(bodies.Where(b => system.Bodies.Any(q => q.Id == b.Id)), b => Assert.Equal(site is not null && site.BodyId == b.Id, b.InAsteroidField));
        }

        if (Site.BodyId.Length > 0)
        {
            Launch("Bea", Site.BodyId);
            Assert.DoesNotContain(_server.SpaceEntitiesFor("Bea"), e => e.Kind == CombatEntityKind.Asteroid && !e.Id.StartsWith("rock:", StringComparison.Ordinal)
                && Math.Sqrt((e.Position.X * e.Position.X) + (e.Position.Z * e.Position.Z)) <= 65);
        }
    }

    [Fact]
    public void OnlyRolledSystems_HaveAField()
    {
        Open();
        int fields = 0;
        foreach (var system in _server.Galaxy.Systems)
        {
            var site = _server.AsteroidFieldForTest(system.Id);
            Assert.True(site is null || system.IsRolled, system.Id);
            fields += site is null ? 0 : 1;
        }

        Assert.True(fields >= 8, $"{fields} fields");
        Assert.DoesNotContain(_server.Galaxy.Systems, s => _server.AsteroidFieldForTest(s.Id) is { } site
            && _server.Galaxy.FindBody(site.BodyId)?.PlanetType == "asteroid_kuba_w");
    }

    // ---------------------------------------------------------------- mined

    [Fact]
    public void LaserAndDrill_OnOneRock_BringExactlyItsOres()
    {
        Open();
        var ada = Launch("Ada");
        var rock = Find("Ada", AsteroidRocks.Metallic, 5, out var recipe);
        int titanium = recipe.Titanium, iron = RockShape.Build(recipe).Count(b => b.Value == "iron_ore");
        Assert.True(titanium > 0);
        Assert.Equal(AsteroidRocks.Hull(5, 0), rock.HullMax);

        Shoot("Ada", rock.Id, 1);
        ada.State.InEva = true;
        ada.State.SelectedHotbarSlot = 0;
        ada.State.Inventory.SetSlot(0, new ItemStack("titanium_drill", 1));
        foreach (var cell in CellsOf(rock.Id, 5).OrderBy(c => c.DistanceSquared(default)).Take(30).ToList())
        {
            for (int hit = 0; hit < 12 && _server.StructureCellForTest(rock.Id, cell.X, cell.Y, cell.Z) != 0; hit++)
            {
                _server.HandleStructureEditForTest("Ada", new StructureEditIntent { StructureId = rock.Id, X = cell.X, Y = cell.Y, Z = cell.Z, Mine = true });
            }
        }

        Assert.True(Brought(ada, AsteroidRocks.TitaniumOre) > 0, "the titanium lies in the core");
        ada.State.InEva = false;
        Shoot("Ada", rock.Id, 20);

        Assert.Null(Rock("Ada", rock.Id));
        Assert.Equal(titanium, Brought(ada, AsteroidRocks.TitaniumOre));
        Assert.Equal(iron, Brought(ada, "iron_ore"));
    }

    [Fact]
    public void WhatOnePilotMines_IsGoneForEveryoneInTheSystem_AndPaidOnce()
    {
        Open();
        var ada = Launch("Ada");
        string other = HomeSystem.Bodies.First(b => b.Id != _server.ActiveLocationId && b.Kind is CelestialKind.Planet or CelestialKind.Moon && !string.IsNullOrEmpty(b.PlanetType)).Id;
        var bea = Launch("Bea", other);
        Assert.NotEqual(_server.SpaceInstanceIdForTest("Ada"), _server.SpaceInstanceIdForTest("Bea"));
        var rock = Find("Ada", AsteroidRocks.Stony, 5, out var recipe);

        Shoot("Ada", rock.Id, 2);
        var twin = Rock("Bea", rock.Id)!;
        Assert.True(twin.Hull < twin.HullMax);
        Assert.InRange(twin.Hull, Rock("Ada", rock.Id)!.Hull - 1f, Rock("Ada", rock.Id)!.Hull + 1f);
        Assert.Contains(_transport.To<StructureBlockChanged>(bea), m => m.StructureId == rock.Id && m.MoreX!.Length > 10);

        Shoot("Bea", rock.Id, 30);
        Assert.Null(Rock("Ada", rock.Id));
        Assert.Contains(_transport.To<SpaceEntityDestroyed>(ada), m => m.Id == rock.Id);
        int iron = RockShape.Build(recipe).Count(b => b.Value == "iron_ore");
        Assert.Equal(iron, ada.State.Inventory.CountOf("iron_ore") + bea.State.Inventory.CountOf("iron_ore") + _server.Ship.Cargo.CountOf("iron_ore"));
    }

    [Fact]
    public void AfterARestart_TheSameBlocksAreGone_AndOwedOreIsNotLost()
    {
        Open();
        var ada = Launch("Ada");
        var rock = Find("Ada", AsteroidRocks.Stony, 7, out var recipe);
        string gone = Find("Ada", AsteroidRocks.Stony, 2, out _).Id, id = rock.Id;
        Shoot("Ada", id, 2);
        Shoot("Ada", gone, 5);
        Assert.Null(Rock("Ada", gone));
        var left = CellsOf(id, 7);
        float hull = rock.Hull;
        int before = Brought(ada, "iron_ore");
        int small = AsteroidRocks.Loot(AsteroidRocks.Stony, 2)[0].Count;

        Restart();
        ada = Launch("Ada");
        Assert.Equal(before, Brought(ada, "iron_ore"));
        Assert.Null(Rock("Ada", gone));
        Assert.Equal(left, CellsOf(id, 7));
        Assert.Equal(hull, Rock("Ada", id)!.Hull, 1);
        Assert.Equal(AsteroidRocks.Hull(7, 0), Rock("Ada", id)!.HullMax);

        Shoot("Ada", id, 30);
        Assert.Equal(RockShape.Build(recipe).Count(b => b.Value == "iron_ore") + small, Brought(ada, "iron_ore"));
    }

    [Fact]
    public void ARock_IsWholeAgain_TwoHoursAfterItWasMined_NotBefore_AndNotInFrontOfAShip()
    {
        Open();
        var ada = Launch("Ada");
        string first = Find("Ada", AsteroidRocks.Stony, 2, out _).Id, second = Find("Ada", AsteroidRocks.Metallic, 4, out _).Id;
        var place = Rock("Ada", first)!.Position;
        Shoot("Ada", first, 5);
        _server.SetWallClockForTest(Noon.AddMinutes(60));
        Shoot("Ada", second, 1);
        _server.ShipMove("Ada", 0f, 400f, 0f);

        _server.SetWallClockForTest(Noon.AddMinutes(119));
        _server.TickForTest(6);
        Assert.Null(Rock("Ada", first));

        _server.SetWallClockForTest(Noon.AddMinutes(121));
        _server.ShipMove("Ada", place.X + 20f, place.Y, place.Z);
        _server.TickForTest(6);
        Assert.Null(Rock("Ada", first)); // a ship is right there

        _server.ShipMove("Ada", 0f, 400f, 0f);
        _transport.Sent.Clear();
        _server.TickForTest(6);
        Assert.Equal(33, Rock("Ada", first)!.HullMax, 15f);
        Assert.Equal(Rock("Ada", first)!.HullMax, Rock("Ada", first)!.Hull);
        Assert.Contains(_transport.To<SpaceShipDesign>(ada), d => d.Id == first && d.Rock is { Length: > 0 });
        Assert.Contains(_transport.To<SpaceState>(ada), s => s.Entities.Any(e => e.Id == first));
        Assert.Null(_server.MinedRockForTest(first));
        Assert.True(Rock("Ada", second)!.Hull < Rock("Ada", second)!.HullMax, "the other one has an hour to go");

        _server.LeaveSpace("Ada"); // and with nobody there
        _server.SetWallClockForTest(Noon.AddMinutes(181));
        _server.EnterSpace("Ada");
        Assert.Equal(Rock("Ada", second)!.HullMax, Rock("Ada", second)!.Hull);
    }

    /// <summary>Review finding AST-1: a rock that was shot to nothing and grew back with nobody there paid nothing any more.</summary>
    [Theory]
    [InlineData(AsteroidRocks.Stony, 2)]
    [InlineData(AsteroidRocks.Metallic, 5)]
    public void ARockShotToNothing_PaysInFullAgain_AfterItGrewBackWithNobodyThere(string family, int radius)
    {
        Open();
        var ada = Launch("Ada");
        string id = Find("Ada", family, radius, out var recipe).Id;
        int iron = RockShape.Build(recipe).Count(b => b.Value == "iron_ore");
        for (int round = 1; round <= 3; round++)
        {
            Assert.Equal(Rock("Ada", id)!.HullMax, Rock("Ada", id)!.Hull);
            Shoot("Ada", id, 30);
            Assert.Null(Rock("Ada", id));
            Assert.Equal(round * iron, Brought(ada, "iron_ore"));
            Assert.Equal(round * recipe.Titanium, Brought(ada, AsteroidRocks.TitaniumOre));
            _server.LeaveSpace("Ada");
            _server.SetWallClockForTest(Noon.AddMinutes(121 * round));
            _server.EnterSpace("Ada");
        }
    }

    /// <summary>Lets the server check for rocks that are due: every five seconds, and a tick checks with the time before it.</summary>
    private void LookAtTheField()
    {
        _server.TickForTest(6);
        _server.TickForTest(6);
    }

    /// <summary>The same with a flight that goes on: a new flight does not bring the rock back early, and then all get it, paid once.</summary>
    [Fact]
    public void WhileAPilotIsNearAMinedRock_ANewFlightDoesNotHaveItEither()
    {
        Open();
        var ada = Launch("Ada");
        var rock = Find("Ada", AsteroidRocks.Stony, 4, out var recipe);
        var place = rock.Position;
        Shoot("Ada", rock.Id, 30);
        _server.SetWallClockForTest(Noon.AddMinutes(121));
        _server.ShipMove("Ada", place.X + 20f, place.Y, place.Z);
        string other = HomeSystem.Bodies.First(b => b.Id != _server.ActiveLocationId && b.Kind is CelestialKind.Planet or CelestialKind.Moon && !string.IsNullOrEmpty(b.PlanetType)).Id;
        var bea = Launch("Bea", other);
        Assert.Null(Rock("Bea", rock.Id));

        _server.ShipMove("Ada", 0f, 400f, 0f);
        _server.ShipMove("Bea", 0f, 400f, 0f);
        LookAtTheField();
        Assert.NotNull(Rock("Ada", rock.Id));
        int before = Brought(ada, "iron_ore") + bea.State.Inventory.CountOf("iron_ore");
        Shoot("Bea", rock.Id, 30);
        Assert.Null(Rock("Ada", rock.Id));
        Assert.Equal(before + RockShape.Build(recipe).Count(b => b.Value == "iron_ore"), Brought(ada, "iron_ore") + bea.State.Inventory.CountOf("iron_ore"));
    }

    /// <summary>Review finding AST-5: a rock grew back only where nobody had ever left the flight.</summary>
    [Fact]
    public void ARock_GrowsBack_WhereAPilotHasLeftTheFlight_ButNotIntoAParkedShip()
    {
        Open();
        var ada = Launch("Ada");
        Launch("Bea");
        Assert.Equal(_server.SpaceInstanceIdForTest("Ada"), _server.SpaceInstanceIdForTest("Bea"));
        var rock = Find("Ada", AsteroidRocks.Stony, 2, out _);
        var place = rock.Position;
        Shoot("Ada", rock.Id, 5);
        Assert.Null(Rock("Bea", rock.Id));
        _server.ShipMove("Bea", 0f, 400f, 0f);
        _server.ShipMove("Ada", place.X + 12f, place.Y, place.Z);
        _server.EnterShipInterior("Ada"); // the ship floats there without its pilot
        Assert.NotNull(_server.OtherSpacePlayers("Bea").SingleOrDefault(p => p.PlayerId == "Ada" && p.Parked));
        _server.SetWallClockForTest(Noon.AddMinutes(121));
        LookAtTheField();
        Assert.Null(Rock("Bea", rock.Id));

        _server.ExitShipToFlight("Ada");
        _server.LeaveSpace("Ada");
        LookAtTheField();
        Assert.NotNull(Rock("Bea", rock.Id));
    }

    /// <summary>Review finding AST-4: the rest of a rock beside a new station went away on the server and stayed on the screen.</summary>
    [Fact]
    public void TheRestOfARockBesideANewStation_StaysUntilTheFlightIsOver()
    {
        Open();
        var ada = Launch("Ada");
        var bea = Launch("Bea");
        var rock = Find("Ada", AsteroidRocks.Stony, 4, out _);
        string id = rock.Id;
        var place = rock.Position;
        Shoot("Ada", id, 1);
        float hull = Rock("Bea", id)!.Hull;
        Assert.InRange(hull, 1f, rock.HullMax - 1f);
        _server.ShipMove("Ada", place.X + 8f, place.Y, place.Z);
        BuildStation(ada);
        _server.LeaveSpace("Ada");
        _server.ShipMove("Bea", 0f, 400f, 0f);
        _server.SetWallClockForTest(Noon.AddMinutes(121));
        _transport.Sent.Clear();
        LookAtTheField();
        Assert.Equal(hull, Rock("Bea", id)!.Hull);
        Assert.DoesNotContain(_transport.To<SpaceState>(bea), s => s.RocksGone is { } gone && gone.Contains(id));
        Shoot("Bea", id, 1);
        Assert.True(Rock("Bea", id) is not { } left || left.Hull < hull, "it can still be mined");

        _server.LeaveSpace("Bea");
        _server.EnterSpace("Bea");
        Assert.Null(Rock("Bea", id));
    }

    [Fact]
    public void ASaveFromBeforeTheFields_LoadsAndGainsThem()
    {
        string old = System.Text.Json.JsonSerializer.Serialize(new { WorldName = "old", Seed = 11 });
        var meta = System.Text.Json.JsonSerializer.Deserialize<WorldMetadata>(old)!;
        Assert.Empty(meta.AsteroidFieldRocks);
        Assert.Equal(Frequency.Normal, meta.Description.AsteroidFields);
    }

    // ---------------------------------------------------------------- who keeps clear

    [Fact]
    public void APlayersStationInTheField_KeepsItsRoom()
    {
        Open();
        var ada = Launch("Ada");
        var rock = Rocks("Ada").First(r => r.BodyRadius < 4f);
        var at = rock.Position;
        _server.ShipMove("Ada", at.X + 8f, at.Y, at.Z);
        BuildStation(ada);
        var before = Rocks("Ada").ToDictionary(r => r.Id, r => r.Position);
        _server.LeaveSpace("Ada");
        _server.EnterSpace("Ada");
        Check();

        // The station is a body of the system now: the field must not move for it.
        Restart();
        Launch("Ada");
        Check();

        void Check()
        {
            Assert.Null(Rock("Ada", rock.Id));
            var now = Rocks("Ada");
            Assert.InRange(now.Count, before.Count - 5, before.Count - 1);
            Assert.All(now, r => Assert.True(before[r.Id].DistanceSquared(r.Position) < 0.01f));
        }
    }

    /// <summary>Builds a station that counts at the place where the pilot is.</summary>
    private void BuildStation(PlayerSession pilot)
    {
        string name = pilot.State.PlayerId;
        pilot.State.InEva = true;
        pilot.State.InstantBuild = true;
        _server.DeployStationCoreForTest(name);
        string station = _server.OwnedStationIdForTest(name)!;
        Assert.NotNull(station);
        for (int i = 1; i <= 11; i++)
        {
            _server.HandleStructureEditForTest(name, new StructureEditIntent { StructureId = station, X = i, Y = 0, Z = 0, Mine = false, ItemKey = "iron_wall" });
        }

        _server.HandleStructureEditForTest(name, new StructureEditIntent { StructureId = station, X = 0, Y = 1, Z = 0, Mine = false, ItemKey = "door_slide" });
        Assert.True(_server.StationIsBoardableForTest(station));
        pilot.State.InEva = false;
    }

    [Fact]
    public void PassingShips_FlyAboveTheRocks_AndAHunterDoesNotGoThroughThem()
    {
        Open(combat: true);
        Launch("Ada");
        _server.ShipMove("Ada", 0f, 900f, 0f); // out of everyone's sight
        var rock = Rocks("Ada").OrderByDescending(r => r.BodyRadius).First();
        var inside = new Vector3f(rock.Position.X + 2f, rock.Position.Y, rock.Position.Z);
        string kind = EnemyCatalog.SpaceDrone;
        var drone = _server.SpawnSpaceHostileForTest("Ada", kind, CombatEntityKind.Drone, inside)!;
        for (int i = 0; i < 80; i++)
        {
            _server.TickForTest(0.5);
            Assert.True(drone.Position.DistanceSquared(rock.Position) >= rock.BodyRadius * rock.BodyRadius, "through a rock");
        }

        Assert.True(drone.Position.Y >= AsteroidFieldSystem.TrafficHeight - 12f, $"a patrol flies over the field, this one at {drone.Position.Y}");

        var flight = ((IAsteroidFieldHost)_server).Flights.Single();
        for (int n = 0; n < 6; n++)
        {
            _server.SpawnTraderForTest("Ada");
        }

        float middleX = rock.Position.X, middleZ = rock.Position.Z;
        foreach (var t in flight.Traders)
        {
            t.Target = new Vector3f(middleX, 0f, middleZ);
            t.DestStationId = t.DestBodyId = string.Empty;
        }

        for (int i = 0; i < 200; i++)
        {
            _server.TickForTest(0.25);
            Assert.DoesNotContain(flight.Traders, t => t.DestStationId.Length == 0 && t.DestBodyId.Length == 0
                && Rocks("Ada").Any(r => r.Position.DistanceSquared(t.Pos) < r.BodyRadius * r.BodyRadius));
        }
    }

    // ---------------------------------------------------------------- the world option

    [Fact]
    public void TheWorldOption_SwitchesTheFieldsOff_AndAnAdminChangesThemForTheNextFlight()
    {
        Open(Frequency.Off);
        var ada = Launch("Ada");
        Assert.Empty(Rocks("Ada"));

        ada.State.Role = PlayerRole.Player;
        _server.SetWorldRulesForTest(ada, new SetWorldRulesIntent { AsteroidFields = "Rare" });
        ada.State.Role = PlayerRole.WorldAdmin;
        _server.SetWorldRulesForTest(ada, new SetWorldRulesIntent { AsteroidFields = "nonsense" });
        Assert.Equal("Off", Setting());
        _server.SetWorldRulesForTest(ada, new SetWorldRulesIntent { AsteroidFields = "17" });
        Assert.Equal("Off", Setting());
        _server.SetWorldRulesForTest(ada, new SetWorldRulesIntent { AsteroidFields = "Rare" });
        Assert.Equal("Rare", Setting());
        Assert.Empty(Rocks("Ada"));
        _server.LeaveSpace("Ada");
        _server.EnterSpace("Ada");
        Assert.InRange(Rocks("Ada").Count, 45, 60);

        Restart();
        Launch("Ada");
        Assert.InRange(Rocks("Ada").Count, 45, 60); // the world keeps it

        string Setting() => _transport.To<ServerRules>(ada).Last().AsteroidFields;
    }

    // ---------------------------------------------------------------- what it costs

    [Fact]
    public void AFullField_TravelsOnce_AndCostsTheServerLittle()
    {
        Open();
        var ada = Launch("Ada");
        int rocks = Rocks("Ada").Count;
        var state = _transport.To<SpaceState>(ada).Last();
        var designs = _transport.To<SpaceShipDesign>(ada).Where(d => d.Rock is { Length: > 0 }).ToList();
        Assert.Equal(rocks, designs.Count);
        Assert.Equal(rocks, state.Entities.Count(e => e.Id.StartsWith("rock:", StringComparison.Ordinal)));
        int designBytes = designs.Sum(d => NetCodec.Encode(d).Length), designJson = designs.Sum(d => NetCodec.EncodeJson(d).Length);
        int first = NetCodec.Encode(state).Length, firstJson = NetCodec.EncodeJson(state).Length;

        Open2Flight(out var old);
        int oldDesigns = _transport.To<SpaceShipDesign>(old).Where(d => d.Id.StartsWith("rock:", StringComparison.Ordinal)).Sum(d => NetCodec.Encode(d).Length);
        _transport.Sent.Clear();
        var rock = Find("Ada", AsteroidRocks.Stony, 7, out _);
        Shoot("Ada", rock.Id, 3);
        var repeated = _transport.To<SpaceState>(ada).Last();
        var oldRepeated = _transport.To<SpaceState>(old).Last();
        int again = NetCodec.Encode(repeated).Length, againJson = NetCodec.EncodeJson(repeated).Length;
        int oldAgain = NetCodec.Encode(oldRepeated).Length, oldAgainJson = NetCodec.EncodeJson(oldRepeated).Length;
        int crater = _transport.To<StructureBlockChanged>(ada).Max(m => NetCodec.Encode(m).Length);

        var tick = Median(200, () => _server.TickForTest(0.05));
        _output.WriteLine($"{rocks} rocks. Entering: state {first} B ({firstJson} B JSON), designs {designBytes} B ({designJson} B JSON; older client {oldDesigns} B).");
        _output.WriteLine($"Repeated state: {again} B ({againJson} B JSON); older client {oldAgain} B ({oldAgainJson} B JSON). A crater: up to {crater} B.");
        _output.WriteLine($"Server tick with two pilots in the field: {tick:0.000} ms.");

        Assert.True(repeated.RocksKept);
        Assert.True(again < 2500 && againJson < 5000, $"a repeated state takes {again} B, {againJson} B as JSON");
        Assert.True(designBytes < 40_000, $"the designs take {designBytes} B");
        Assert.True(crater < 1400, $"a crater takes {crater} B");
        Assert.True(tick < 5.0, $"a tick takes {tick} ms");
    }

    /// <summary>A second pilot in the same flight, with a client from before the fields.</summary>
    private void Open2Flight(out PlayerSession old)
    {
        old = Launch("Veteran", keepsRocks: false);
        Assert.Equal(_server.SpaceInstanceIdForTest("Ada"), _server.SpaceInstanceIdForTest("Veteran"));
    }

    private static double Median(int n, Action act)
    {
        var ms = new List<double>();
        for (int i = 0; i < n; i++)
        {
            long t0 = Stopwatch.GetTimestamp();
            act();
            ms.Add(Stopwatch.GetElapsedTime(t0).TotalMilliseconds);
        }

        ms.Sort();
        return ms[n / 2];
    }
}
