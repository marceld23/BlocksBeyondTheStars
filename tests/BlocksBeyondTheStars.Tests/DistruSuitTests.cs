// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4446 part 2, the DISTRU-Corporation's gear: the four-piece protective suit — worn complete on a world with toxic air the
/// oxygen holds and the corrosive air does nothing; everywhere else, and with a piece missing, it is a suit like any other —
/// its look (style 7 in the one gear mask, <see cref="GearLook.StyleDistru"/>), and the atom blaster with its green laser.
/// </summary>
public sealed class DistruSuitTests : IDisposable
{
    private static readonly GameContent Content = TestContent.Shared;

    private static readonly string[] Suit = { "distru_helmet", "distru_suit", "distru_leggings", "distru_boots" };

    private readonly string _root;
    private readonly GameContent _content;
    private readonly List<SqliteWorldRepository> _repos = new();

    public DistruSuitTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "bbts_distru_" + Guid.NewGuid().ToString("N"));
        _content = TestContent.Fresh();
        var toxic = _content.GetPlanet("toxic_world")!;
        toxic.CorrosiveAirChance = 1; // every toxic world here rolls corrosive air and toxic water
        toxic.WaterDamageChance = 1;
    }

    public void Dispose()
    {
        foreach (var repo in _repos)
        {
            repo.Dispose();
        }

        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static Func<string, bool> Wearing(params string[] keys) => key => keys.Contains(key);

    // ---------------- The look (GearLook) ----------------

    [Theory]
    [InlineData("distru_helmet", GearLook.Helmet, GearLook.HeadStyleShift)]
    [InlineData("distru_suit", GearLook.Chest, GearLook.ChestStyleShift)]
    [InlineData("distru_leggings", GearLook.Legs, GearLook.LegsStyleShift)]
    [InlineData("distru_boots", GearLook.Boots, GearLook.BootsStyleShift)]
    public void EachPiece_SetsItsSlotBit_AndTheDistruStyle(string item, int slotBit, int shift)
    {
        int mask = GearLook.Mask(Wearing(item));

        Assert.Equal(slotBit | GearLook.Style(shift, GearLook.StyleDistru), mask); // an older client draws a plain piece there
        Assert.Equal(GearLook.StyleDistru, (mask >> shift) & GearLook.StyleBits);
        Assert.True(GearLook.Has(GearLook.Mask(Wearing(item)), slotBit), $"{item} draws in the wrong slot");
    }

    [Fact]
    public void TheStyle_IsTheLastValueThreeBitsHold_AndTheFullSuitDecodesSlotBySlot()
    {
        Assert.Equal(7, GearLook.StyleDistru);
        Assert.Equal(GearLook.StyleBits, GearLook.StyleDistru);

        int full = GearLook.Mask(Wearing(Suit.Append("suit_lamp").Append("jetpack").ToArray())) | GearLook.LampLit;
        Assert.Equal(GearLook.StyleDistru, GearLook.HeadStyle(full));
        Assert.Equal(GearLook.StyleDistru, GearLook.ChestStyle(full));
        Assert.Equal(GearLook.StyleDistru, GearLook.LegsStyle(full));
        Assert.Equal(GearLook.StyleDistru, GearLook.BootsStyle(full));
        Assert.True(GearLook.Has(full, GearLook.Helmet | GearLook.Chest | GearLook.Legs | GearLook.Boots | GearLook.Jetpack | GearLook.Lamp));
        Assert.False(GearLook.Has(full, GearLook.SocketDisc)); // style 7 everywhere stays below bit 28
        Assert.False(GearLook.Has(full, GearLook.CarryingOverhead));
        Assert.True(full > 0);

        // Mixed with another set, each slot keeps its own style.
        int mixed = GearLook.Mask(Wearing("distru_helmet", "ressaw_suit", "guardian_legs", "distru_boots"));
        Assert.Equal(GearLook.StyleDistru, GearLook.HeadStyle(mixed));
        Assert.Equal(GearLook.StyleRessaw, GearLook.ChestStyle(mixed));
        Assert.Equal(GearLook.StyleGuardian, GearLook.LegsStyle(mixed));
        Assert.Equal(GearLook.StyleDistru, GearLook.BootsStyle(mixed));
    }

    [Fact]
    public void APresenceInTheFullSuit_SurvivesTheWire_AndStaysUnderTheCompressionThreshold()
    {
        int mask = GearLook.Mask(Wearing(Suit)) | GearLook.Lamp | GearLook.LampLit;
        var presence = new PlayerPresence { PlayerId = "p1", Name = "Alice", X = 1f, Y = 64f, Z = 2f, Gear = mask };

        byte[] encoded = NetCodec.Encode(presence);
        var back = Assert.IsType<PlayerPresence>(NetCodec.Decode(encoded));
        Assert.Equal(mask, back.Gear);
        Assert.True(encoded.Length < NetCodec.CompressionMinLengthBytes, $"{encoded.Length} bytes");
    }

    // ---------------- The set rule (SuitEquipment) and the content ----------------

    [Fact]
    public void OnlyAllFourPieces_AreTheCompleteSuit()
    {
        var items = Content.Items.Values;
        Assert.True(SuitEquipment.DistruSuitComplete(items, Wearing(Suit)));
        foreach (string missing in Suit)
        {
            Assert.False(SuitEquipment.DistruSuitComplete(items, Wearing(Suit.Where(k => k != missing).ToArray())), $"without {missing}");
        }

        Assert.False(SuitEquipment.DistruSuitComplete(items, Wearing("distru_helmet", "distru_suit", "distru_leggings", "ressaw_boots")));
        Assert.False(SuitEquipment.RessawSuitComplete(items, Wearing(Suit))); // the two suits are two sets

        var flagged = items.Where(i => i.DistruSuit).Select(i => i.Key).OrderBy(k => k, StringComparer.Ordinal);
        Assert.Equal(Suit.OrderBy(k => k, StringComparer.Ordinal), flagged);
    }

    [Fact]
    public void ThePieces_AreAWorkSuit_AboutTheFirstArmourTier_AndLeaveTheBackAndTheTankFree()
    {
        var items = Content.Items.Values;
        float distru = SuitEquipment.ArmorResistance(items, Wearing(Suit));
        float first = SuitEquipment.ArmorResistance(items, Wearing("helmet", "armor_chest", "armor_legs", "boots"));
        Assert.InRange(distru, first - 0.051f, first + 0.051f);
        Assert.True(distru < SuitEquipment.ArmorResistance(items, Wearing("titan_helmet", "titan_chest", "titan_legs", "titan_boots")));

        // A single piece keeps out a little corrosion — less than the first liner, so a liner always wins.
        float firstLiner = Content.GetItem("suit_liner_1")!.CorrosionResistance;
        foreach (string key in Suit)
        {
            var def = Content.GetItem(key)!;
            Assert.InRange(def.CorrosionResistance, 0.01f, firstLiner - 0.01f);
            Assert.True(SuitEquipment.IsSuitGear(def), key);
            Assert.NotEqual("back", def.EquipSlot);
            Assert.NotEqual("tank", def.EquipSlot);
        }
    }

    [Fact]
    public void TheSuitAndTheBlaster_AreResearchedAndCrafted_WithoutTheVendorCounter()
    {
        foreach (string key in new[] { "distru_suit", "atom_blaster" })
        {
            var bp = Content.GetBlueprint(key)!;
            Assert.True(bp.KnowledgeCost > 0, $"{key} is researched with knowledge");
            Assert.Contains(bp.UnlockCost, c => c.Item == "data_fragment");
            Assert.True(string.IsNullOrEmpty(bp.HiddenUntil), $"{key} is listed on the research screen");
            Assert.All(bp.Prerequisites, pre => Assert.NotNull(Content.GetBlueprint(pre)));
        }

        Assert.Equal("Suit", Content.GetBlueprint("distru_suit")!.Category);
        Assert.Equal("Weapon", Content.GetBlueprint("atom_blaster")!.Category);
        Assert.Contains("laser_pistol", Content.GetBlueprint("atom_blaster")!.Prerequisites);

        foreach (string piece in Suit)
        {
            var recipe = Content.GetRecipe(piece)!;
            Assert.Equal("distru_suit", recipe.RequiredBlueprint);
            Assert.Equal(CraftingStation.Workshop, recipe.Station);
            Assert.Contains(recipe.Inputs, i => i.Item == "polymer");
        }

        Assert.Contains(Content.GetRecipe("distru_helmet")!.Inputs, i => i.Item == "glass"); // the eye strip
        var blaster = Content.GetRecipe("atom_blaster")!;
        Assert.Equal("atom_blaster", blaster.RequiredBlueprint);
        Assert.Contains(blaster.Inputs, i => i.Item == "laser_pistol" && i.Count == 1); // an upgrade
    }

    [Fact]
    public void TheAtomBlaster_IsARangedLaser_BetweenTheLaserPistolAndTheGuardianLaser_WithAGreenBeam()
    {
        var blaster = Content.GetItem("atom_blaster")!.Tool!;
        var pistol = Content.GetItem("laser_pistol")!.Tool!;
        var guardian = Content.GetItem("guardian_laser")!.Tool!;

        Assert.Equal(ToolKind.Weapon, blaster.Kind);
        Assert.True(MeleeRules.IsRanged(blaster));
        Assert.InRange(blaster.Damage, pistol.Damage + 1f, guardian.Damage - 1f);
        Assert.InRange(blaster.Range, pistol.Range, guardian.Range);
        Assert.Equal(pistol.EnergyPerUse, blaster.EnergyPerUse);
        Assert.Equal("laser", blaster.Fx!.Style);
        Assert.Equal("#39ff14", blaster.Fx.Color);
        Assert.Equal("#d8ffd0", blaster.Fx.Color2);
        Assert.All(Content.GetItem("atom_blaster")!.HeldModel!, part => Assert.True(part.IsValid()));
    }

    // ---------------- The rule on the server ----------------

    private SvGameServer NewServer(string world, string planet)
    {
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, world));
        _repos.Add(repo);
        var config = new ServerConfig { WorldName = world, Seed = 77, StartPlanet = planet, AutoSaveIntervalMinutes = 9999, PlaceStarterShip = false };
        var server = new SvGameServer(config, _content, new LoopbackServerTransport(new LoopbackLink()), repo);
        server.Start();
        return server;
    }

    private static void TickSeconds(SvGameServer server, double seconds)
    {
        for (double t = 0; t < seconds; t += 0.1)
        {
            server.Tick(0.1);
        }
    }

    private static PlayerState OnFootOutside(SvGameServer server, string name, params string[] wearing)
    {
        var p = server.AddLocalPlayer(name).State;
        foreach (string key in wearing)
        {
            TestGear.Wear(p, key);
        }

        p.AboardShip = false;
        p.InEva = false;
        p.Position = new Vector3f(500.5f, 150f, 500.5f); // in the open, high above any terrain
        p.Oxygen = 50f;
        p.Health = 100f;
        return p;
    }

    [Fact]
    public void TheFullSuit_OnAToxicWorld_HoldsTheOxygen_KeepsTheCorrosiveAirOut_AndVegaSaysSoOnce()
    {
        var server = NewServer("full", "toxic_world");
        Assert.True(server.ActiveTraitsForTest.CorrosiveAir);
        var bare = OnFootOutside(server, "Bare");
        var three = OnFootOutside(server, "Three", Suit.Take(3).ToArray());
        var full = OnFootOutside(server, "Full", Suit);

        TickSeconds(server, 10);

        // Without the suit and with three pieces: the tank drains and the air corrodes, as before.
        Assert.True(bare.Oxygen < 50f, "the bare suit drains on a toxic world");
        Assert.True(bare.Health < 100f, "the corrosive air hurts");
        Assert.True(three.Oxygen < 50f, "three pieces do nothing special");
        Assert.True(three.Health < 100f, "three pieces do nothing special");
        Assert.True(three.Health > bare.Health, "but each piece keeps out a little corrosion");

        // The complete suit: the tank refills as under breathable air, the air does nothing, the HUD names the filter.
        Assert.True(full.Oxygen > 50f, $"the filter holds the tank ({full.Oxygen})");
        Assert.Equal(100f, full.Health);
        Assert.Equal(SvGameServer.DistruFilterSource, full.LifeSupportSource);
        Assert.Equal(0, bare.LifeSupportSource);
        Assert.Single(server.MilestonesForTest(full.PlayerId), m => m == "vega:hint:distru_suit");
        Assert.DoesNotContain("vega:hint:distru_suit", server.MilestonesForTest(three.PlayerId));

        // Taking a piece off ends it at once.
        TestGear.TakeOff(full, "distru_boots");
        full.Oxygen = 50f;
        TickSeconds(server, 3);
        Assert.True(full.Oxygen < 50f, "a piece off: the tank drains again");
        Assert.Equal(0, full.LifeSupportSource);
    }

    [Fact]
    public void TheFullSuit_UnderWater_OnASpacewalk_AndAboveTheAtmosphere_DrainsAsBefore_AndToxicWaterStillBurns()
    {
        var server = NewServer("places", "toxic_world");
        Assert.True(server.ActiveTraitsForTest.ToxicWater);

        var diver = OnFootOutside(server, "Diver", Suit);
        var water = _content.GetBlock("water")!.NumericId;
        server.World.SetBlock(new Vector3i(500, 150, 500), water);
        server.World.SetBlock(new Vector3i(500, 151, 500), water);

        var walker = OnFootOutside(server, "Walker", Suit);
        walker.Position = new Vector3f(520.5f, 150f, 500.5f);
        walker.AboardShip = true; // a spacewalk keeps the ship bond; InEva is what makes it one
        walker.InEva = true;

        var climber = OnFootOutside(server, "Climber", Suit);
        climber.Position = new Vector3f(540.5f, 260f, 500.5f); // above the toxic world's atmosphere line (200)

        TickSeconds(server, 8);

        Assert.True(diver.Oxygen < 50f, "under water the suit runs on its tank");
        Assert.True(diver.Health < 100f, "toxic water still burns through the suit");
        Assert.True(walker.Oxygen < 50f, "a spacewalk drains");
        Assert.True(climber.AboveAtmosphere);
        Assert.True(climber.Oxygen < 50f, "above the atmosphere there is no air to filter");
        Assert.All(new[] { diver, walker, climber }, p => Assert.NotEqual(SvGameServer.DistruFilterSource, p.LifeSupportSource));
    }

    [Fact]
    public void TheFullSuit_OnAnAirlessWorld_DrainsAsBefore()
    {
        var server = NewServer("airless", "asteroid");
        Assert.False(server.AtmospherePresent);
        var spawn = server.AddLocalPlayer("Spawn").State.Position; // a spot on the rock, below its atmosphere line
        var p = OnFootOutside(server, "Rock", Suit);
        p.Position = spawn;

        TickSeconds(server, 3);

        Assert.False(p.AboveAtmosphere);
        Assert.True(p.Oxygen < 50f, "nothing to filter on an asteroid");
        Assert.NotEqual(SvGameServer.DistruFilterSource, p.LifeSupportSource);
        Assert.DoesNotContain("vega:hint:distru_suit", server.MilestonesForTest(p.PlayerId));
    }

    [Fact]
    public void TheAtomBlaster_FiresThroughTheNormalRangedPath_AndDrawsSuitEnergy()
    {
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "blaster"));
        _repos.Add(repo);
        var config = new ServerConfig
        {
            WorldName = "blaster",
            Seed = 4242,
            StartPlanet = "jungle",
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
            World = { TerrainGeneration = 0 }, // the classic relief, as WeaponTests: the player sits at a fixed (0, 64, 0)
        };
        var server = new SvGameServer(config, Content, new LoopbackServerTransport(new LoopbackLink()), repo);
        server.Start();
        var p = server.AddLocalPlayer("Gunner").State;
        p.AboardShip = false;
        p.Position = new Vector3f(0, 64, 0);
        p.SuitEnergy = 100f;

        server.Tick(6.0);
        var creature = server.Creatures.OrderBy(c => c.HullMax).First();
        creature.Position = new Vector3f(0, 64, 12); // out of melee reach
        p.Inventory.SetSlot(0, new ItemStack("atom_blaster", 1));
        p.SelectedHotbarSlot = 0;

        float hull = creature.Hull;
        server.AttackEntity("Gunner", creature.Id);

        bool hit = server.Creatures.All(c => c.Id != creature.Id) || server.Creatures.First(c => c.Id == creature.Id).Hull < hull;
        Assert.True(hit, "the green laser reaches twelve blocks");
        Assert.Equal(100f - Content.GetItem("atom_blaster")!.Tool!.EnergyPerUse, p.SuitEnergy, 3);
    }
}
