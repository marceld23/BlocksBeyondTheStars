// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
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
/// The Aquaris gear on the server (#4928, #4929, #4930): the stone triangle hits up to three robots with one press and pays
/// once, and everybody nearby sees every stone fly; the stone drill and the pump stones reach 12 m while building keeps 8; the
/// light stones are a lamp without a beam; the full armour halves the air use in water only.
/// </summary>
public sealed class AquarisGearTests : IDisposable
{
    private const float Sky = 200f; // free air: nothing in the way, and below the atmosphere line
    private static readonly string[] Suit = { "aquaris_helmet", "aquaris_chest", "aquaris_legs", "aquaris_boots" };

    private readonly string _root;
    private readonly GameContent _content;
    private readonly List<SqliteWorldRepository> _repos = new();

    public AquarisGearTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "bbts_aquaris_" + Guid.NewGuid().ToString("N"));
        _content = TestContent.Shared;
    }

    public void Dispose()
    {
        try
        {
            _repos.ForEach(r => r.Dispose());
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // a locked temp file is no test failure
        }
    }

    private SvGameServer Start(string name, RecordingTransport transport)
    {
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        _repos.Add(repo);
        var config = new ServerConfig
        {
            WorldName = name,
            Seed = 11,
            StartPlanet = "varied",
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
        }.Lean();
        config.Rules.AggressiveAliens = AlienActivity.Off;
        config.Rules.CreatureAbundance = AlienActivity.Off;
        var server = new SvGameServer(config, _content, transport, repo);
        server.Start();
        return server;
    }

    private static PlayerSession OnFoot(SvGameServer server, string name, float x, float z, string? held = null)
    {
        var s = server.AddLocalPlayer(name);
        s.State.AboardShip = false;
        s.State.Position = new Vector3f(x, Sky, z);
        if (held is not null)
        {
            s.State.Inventory.SetSlot(6, new ItemStack(held, 1));
            s.State.SelectedHotbarSlot = 6;
        }

        return s;
    }

    private static CombatEntity Robot(SvGameServer server, float x, float z)
    {
        server.SpawnPlanetEnemyAtForTest(new Vector3f(x, Sky, z), 0f);
        var robot = server.PlanetEnemies[^1];
        robot.HullMax = robot.Hull = 500f;
        return robot;
    }

    private static List<ActionFx> ShotsSeenBy(RecordingTransport t, PlayerSession who)
        => t.Sent.Where(x => x.Conn == who.ConnectionId && x.Msg is ActionFx { Kind: FxActionKinds.Shot }).Select(x => (ActionFx)x.Msg).ToList();

    // ---------------- #4929: the stone triangle ----------------

    [Fact]
    public void TheTriangle_HitsThreeRobots_PaysOnce_AndTheOthersSeeTheStones()
    {
        var t = new RecordingTransport();
        var server = Start("volley", t);
        var alice = OnFoot(server, "Alice", 100.5f, 100.5f, "aquaris_triangle");
        var bob = OnFoot(server, "Bob", 100.5f, 106f);
        var tool = _content.GetItem("aquaris_triangle")!.Tool!;
        var aimed = Robot(server, 114f, 100.5f);
        var near = Robot(server, 109f, 103f);   // 16 degrees to the side
        var next = Robot(server, 112f, 97f);    // 17 degrees
        var fourth = Robot(server, 116f, 102f); // in the cone too, but three stones are three targets
        var aside = Robot(server, 104f, 108f);  // 65 degrees: nobody pointed there
        float energy = alice.State.SuitEnergy;

        t.Sent.Clear();
        server.AttackEntity("Alice", aimed.Id, 1f, 0f, 0f);

        Assert.Equal(500f - tool.Damage, aimed.Hull, 3);
        Assert.Equal(500f - tool.Damage, near.Hull, 3);
        Assert.Equal(500f - tool.Damage, next.Hull, 3);
        Assert.Equal(500f, fourth.Hull);
        Assert.Equal(500f, aside.Hull);
        Assert.Equal(energy - tool.EnergyPerUse, alice.State.SuitEnergy, 3);

        // The shooter's client relays the first shot itself; the server adds the other two for everybody else.
        var seen = ShotsSeenBy(t, bob);
        Assert.Equal(new[] { 109f, 112f }, seen.Select(f => f.ToX).ToArray());
        Assert.All(seen, f => Assert.Equal("aquaris_triangle", f.ItemKey));
        Assert.Empty(ShotsSeenBy(t, alice));

        server.AttackEntity("Alice", aimed.Id, 1f, 0f, 0f); // the cooldown is one for all three
        Assert.Equal(500f - tool.Damage, near.Hull, 3);
    }

    [Fact]
    public void TheTriangle_SparesAnimals_TalkingRobbers_AndWhateverStandsBehindAWall()
    {
        var t = new RecordingTransport();
        var server = Start("volley_spared", t);
        OnFoot(server, "Alice", 100.5f, 100.5f, "aquaris_triangle");
        var bob = OnFoot(server, "Bob", 106f, 101.5f);
        var aimed = Robot(server, 114f, 100.5f);
        var hidden = Robot(server, 110f, 104f);
        string animalId = server.SpawnCreatureAtForTest(new Vector3f(107f, Sky, 101f));
        server.SpawnBanditAtForTest(new Vector3f(108f, Sky, 99f), "Alice");
        var robber = server.Bandits.Single();
        float robberHull = robber.Hull;
        var animal = server.Creatures.Single(c => c.Id == animalId);
        float animalHull = animal.Hull;
        float bobHealth = bob.State.Health;
        var stone = _content.GetBlock("stone")!.NumericId;
        for (int y = 0; y < 3; y++) // a wall half way to the hidden robot
        {
            for (int z = 101; z <= 104; z++)
            {
                server.World.SetBlock(new Vector3i(105, (int)Sky + y, z), stone);
            }
        }

        t.Sent.Clear();
        server.AttackEntity("Alice", aimed.Id, 1f, 0f, 0f);

        Assert.True(aimed.Hull < 500f, "the aimed robot is hit");
        Assert.Equal(500f, hidden.Hull);
        Assert.Equal(robberHull, robber.Hull);
        Assert.Equal(animalHull, animal.Hull);
        Assert.Equal(bobHealth, bob.State.Health);

        // Nobody else to hit: all stones fly to the first target.
        Assert.All(ShotsSeenBy(t, bob), f => Assert.Equal(114f, f.ToX, 2));
        Assert.Equal(2, ShotsSeenBy(t, bob).Count);
    }

    [Fact]
    public void AnOrdinaryWeapon_StillHitsOneTarget()
    {
        var t = new RecordingTransport();
        var server = Start("volley_one", t);
        OnFoot(server, "Alice", 100.5f, 100.5f, "aquaris_ring");
        var bob = OnFoot(server, "Bob", 100.5f, 106f);
        var aimed = Robot(server, 114f, 100.5f);
        var near = Robot(server, 109f, 101f);

        t.Sent.Clear();
        server.AttackEntity("Alice", aimed.Id, 1f, 0f, 0f);

        Assert.Equal(500f - _content.GetItem("aquaris_ring")!.Tool!.Damage, aimed.Hull, 3);
        Assert.Equal(500f, near.Hull);
        Assert.Empty(ShotsSeenBy(t, bob));
    }

    // ---------------- #4928: reach ----------------

    [Fact]
    public void TheStoneDrill_ReachesTwelveMetres_OverTheSeamToo_ButBuildsAtEight()
    {
        var server = Start("reach", new RecordingTransport());
        int circ = server.World.Circumference;
        var p = OnFoot(server, "Miner", circ - 1.5f, 50.5f, "aquaris_drill");
        var mud = _content.GetBlock("mud")!.NumericId;
        var far = new Vector3i(9, (int)Sky, 50);       // ten blocks on, across the seam of the world
        var tooFar = new Vector3i(14, (int)Sky, 50);
        server.World.SetBlock(far, mud);
        server.World.SetBlock(tooFar, mud);

        server.MineBlockOnce("Miner", tooFar.X, tooFar.Y, tooFar.Z);
        Assert.False(server.World.GetBlock(tooFar).IsAir, "fifteen blocks are out of reach for the stone drill too");

        p.State.Inventory.SetSlot(5, new ItemStack("diamond_drill", 1));
        p.State.SelectedHotbarSlot = 5;
        server.MineBlockOnce("Miner", far.X, far.Y, far.Z);
        Assert.False(server.World.GetBlock(far).IsAir, "every other drill keeps the normal reach");

        p.State.SelectedHotbarSlot = 6;
        server.MineBlockOnce("Miner", far.X, far.Y, far.Z);
        Assert.True(server.World.GetBlock(far).IsAir, "the stone drill takes a block ten metres away");
    }

    /// <summary>The client aims at a flame as far as the held drill reaches, so the server takes the hit from there too.</summary>
    [Fact]
    public void TheStoneDrill_StampsOutAFlame_AsFarAsItMines_AndOtherDrillsDoNot()
    {
        var server = Start("flame", new RecordingTransport());
        var p = OnFoot(server, "Miner", 100.5f, 50.5f, "aquaris_drill");
        var flame = new Vector3i(111, (int)Sky, 50);
        server.World.SetBlock(flame, _content.GetBlock("fire")!.NumericId);

        p.State.Inventory.SetSlot(5, new ItemStack("diamond_drill", 1));
        p.State.SelectedHotbarSlot = 5;
        server.MineBlockOnce("Miner", flame.X, flame.Y, flame.Z);
        Assert.False(server.World.GetBlock(flame).IsAir, "every other drill keeps the normal reach");

        p.State.SelectedHotbarSlot = 6;
        server.MineBlockOnce("Miner", flame.X, flame.Y, flame.Z);
        Assert.True(server.World.GetBlock(flame).IsAir, "the stone drill reaches a flame eleven blocks away");
    }

    [Fact]
    public void ThePumpStones_DrawFromTwelveMetres_AndTheFluidPumpFromEight()
    {
        var server = Start("pump", new RecordingTransport());
        var p = OnFoot(server, "Pumper", 100.5f, 100.5f);
        p.State.Inventory.Add("fluid_pump", 1, 1);
        p.State.Inventory.Add("aquaris_pump", 1, 1);
        var cell = new Vector3i(111, (int)Sky, 100);
        var aim = new Vector3f(cell.X + 0.5f, cell.Y + 0.5f, cell.Z + 0.5f);
        server.World.SetBlock(cell, _content.GetBlock("oil")!.NumericId);

        server.UseGadgetForTest("Pumper", "fluid_pump", aim);
        Assert.Equal(0, p.State.Inventory.CountOf("oil"));

        server.UseGadgetForTest("Pumper", "aquaris_pump", aim);
        Assert.Equal(1, p.State.Inventory.CountOf("oil"));
        Assert.True(server.World.GetBlock(cell).IsAir);
        Assert.True(server.GadgetCooldownForTest("Pumper", "aquaris_pump") > 0);
    }

    [Fact]
    public void MineReach_IsTheNormalReach_ForEveryToolButTheStones()
    {
        Assert.Equal(MiningRules.NormalReach, MiningRules.MineReach(null));
        Assert.Equal("aquaris_drill", Assert.Single(_content.Items.Values, i => MiningRules.MineReach(i.Tool) > MiningRules.NormalReach).Key);
        Assert.Equal(12f, MiningRules.MineReach(_content.GetItem("aquaris_drill")!.Tool));
        Assert.Equal(12f, MiningRules.PumpReach(_content.GetItem("aquaris_pump")!.Tool)); // the pump digs no farther by hand, only its pumping reaches
        Assert.Equal(MiningRules.NormalReach, MiningRules.PumpReach(_content.GetItem("fluid_pump")!.Tool));
        Assert.True(MiningRules.IsFluidPump("fluid_pump"));
        Assert.True(MiningRules.IsFluidPump("aquaris_pump"));
        Assert.False(MiningRules.IsFluidPump("terrain_blaster"));
        Assert.False(MiningRules.IsFluidPump(null));
    }

    [Fact]
    public void TheScannerEye_IsTheAdvancedScanner()
    {
        var eye = _content.GetItem("aquaris_scanner")!.Tool!;
        var best = _content.Items.Values.Where(i => i.Tool is { Kind: ToolKind.Scanner } && i.Key != "aquaris_scanner").OrderByDescending(i => i.Tool!.Tier).First().Tool!;
        Assert.Equal(ToolKind.Scanner, eye.Kind);
        Assert.Equal(best.Tier, eye.Tier);
        Assert.Equal(best.EnergyPerUse, eye.EnergyPerUse);
    }

    // ---------------- #4928: the light stones ----------------

    [Fact]
    public void TheLightStones_AreALamp_WithoutABeam_AndReachTheOthers()
    {
        var stones = _content.GetItem("aquaris_light");
        Assert.True(SuitEquipment.IsLamp(stones));
        Assert.False(SuitEquipment.IsBeamLamp(stones));
        Assert.True(SuitEquipment.IsBeamLamp(_content.GetItem("suit_lamp")));
        Assert.True(SuitEquipment.IsBeamLamp(_content.GetItem("ressaw_lamp")));

        var t = new RecordingTransport();
        var server = Start("light", t);
        var alice = OnFoot(server, "Alice", 100.5f, 100.5f);
        var bob = OnFoot(server, "Bob", 103f, 100.5f);
        TestGear.TakeOff(alice.State, "suit_lamp"); // a new player starts with one
        alice.LampOn = true;
        Assert.False(GearLook.LightStonesLit(SeenGear(server, t, alice, bob)), "no stones worn, no light");

        TestGear.Wear(alice.State, "aquaris_light");
        int mask = SeenGear(server, t, alice, bob);
        Assert.True(GearLook.LightStonesLit(mask));
        Assert.False(GearLook.Has(mask, GearLook.Lamp), "no helmet lamp, so no beam");

        TestGear.Wear(alice.State, "suit_lamp"); // both worn: the stones shine, the suit lamp rests
        mask = SeenGear(server, t, alice, bob);
        Assert.True(GearLook.LightStonesLit(mask));
        Assert.False(GearLook.Has(mask, GearLook.Lamp), "both bits would draw a beam");

        alice.LampOn = false; // off: the lamp is back on the helmet, dark
        mask = SeenGear(server, t, alice, bob);
        Assert.True(GearLook.Has(mask, GearLook.Lamp));
        Assert.False(GearLook.Has(mask, GearLook.LampLit));

        alice.LampOn = true;
        TestGear.TakeOff(alice.State, "aquaris_light"); // without the stones the beam is as it always was
        Assert.True(GearLook.Has(SeenGear(server, t, alice, bob), GearLook.Lamp | GearLook.LampLit));
    }

    private static int SeenGear(SvGameServer server, RecordingTransport t, PlayerSession who, PlayerSession by)
    {
        t.Sent.Clear();
        for (int i = 0; i < 12; i++)
        {
            server.TickForTest(0.1);
        }

        return t.Sent.Where(x => x.Conn == by.ConnectionId && x.Msg is PlayerPresence p && p.PlayerId == who.State.PlayerId)
            .Select(x => ((PlayerPresence)x.Msg).Gear).Last();
    }

    // ---------------- #4930: the armour ----------------

    [Fact]
    public void TheFullArmour_HalvesTheAirUse_InWaterOnly()
    {
        var server = Start("dive", new RecordingTransport());
        var p = OnFoot(server, "Diver", 500.5f, 500.5f);
        float plain = AirSpent(server, p, "water");
        Assert.True(plain > 0f, "diving costs air");

        foreach (string piece in Suit.Take(3))
        {
            TestGear.Wear(p.State, piece);
        }

        Assert.Equal(plain, AirSpent(server, p, "water"), 0.001f); // three pieces are ordinary armour
        TestGear.Wear(p.State, Suit[3]);
        Assert.Equal(plain * AquarisSuitRules.AirUse, AirSpent(server, p, "water"), 0.001f);
        Assert.Equal(plain, AirSpent(server, p, "oil"), 0.001f);
        Assert.Equal(plain, AirSpent(server, p, "ressaw"), 0.001f); // no second diving suit for Ressaw
    }

    private float AirSpent(SvGameServer server, PlayerSession p, string liquid)
    {
        var at = p.State.Position;
        for (int y = 0; y < 2; y++)
        {
            server.World.SetBlock(new Vector3i(500, (int)Sky + y, 500), _content.GetBlock(liquid)!.NumericId);
        }

        p.State.Oxygen = 50f;
        p.State.Health = 100f;
        for (int i = 0; i < 5; i++)
        {
            p.State.Position = at;
            server.TickForTest(0.1);
        }

        return 50f - p.State.Oxygen;
    }

    [Fact]
    public void TheAirUse_NeverFallsBelowTheExistingFloor()
    {
        var body = BodyUpgrades.Of(new[] { "hyper_lung_2" }, _content.GetItem);
        Assert.Equal(AquarisSuitRules.AirUse, BodyUpgrades.OxygenDrainFactor(null, default, AquarisSuitRules.AirUse), 3);
        Assert.Equal(BodyUpgrades.MinOxygenDrain, BodyUpgrades.OxygenDrainFactor(null, body, AquarisSuitRules.AirUse), 3);
    }

    [Fact]
    public void WaterIsWater_AndNoOtherLiquidIs()
    {
        Assert.True(AquarisSuitRules.IsWater(_content.GetBlock("water"), wet: true));
        Assert.True(AquarisSuitRules.IsWater(_content.GetBlock("flora_kelp"), wet: true)); // a plant the water surrounds
        Assert.False(AquarisSuitRules.IsWater(_content.GetBlock("flora_kelp"), wet: false));
        foreach (var liquid in _content.Blocks.Values.Where(b => (b.Liquid && b.Key != "water") || b.Key == "lava"))
        {
            Assert.False(AquarisSuitRules.IsWater(liquid, wet: true), liquid.Key);
        }
    }

    // ---------------- #4929: the robot companion takes both weapons ----------------

    [Theory]
    [InlineData("aquaris_ring")]
    [InlineData("aquaris_triangle")]
    public void TheRobotCompanion_CarriesTheStones_AsAnyWeapon(string key)
    {
        var item = _content.GetItem(key)!;
        Assert.Equal(RobotGear.WeaponPiece, RobotGear.PieceOf(item));
        // #4920: a weapon with a pause of more than a second counts per second, like the rifles.
        float perSecond = item.Tool!.Damage / System.Math.Max(1f, item.Tool.CooldownSeconds);
        Assert.Equal(RobotGear.WeaponDamageShare * perSecond, RobotGear.ShotDamage(item, 1f), 3);
    }
}
