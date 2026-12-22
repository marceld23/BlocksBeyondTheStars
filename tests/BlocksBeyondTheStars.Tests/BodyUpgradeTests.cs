// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Bio;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// Bionics and cyberware (#4531): the body's six places, the formulas and caps, where a part may be changed, what the
/// installed parts do on the server, and that they never help against another player.
/// </summary>
public sealed class BodyUpgradeTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_body_" + Guid.NewGuid().ToString("N"));
    private readonly GameContent _content = TestContent.Shared;
    private readonly List<SqliteWorldRepository> _repos = new();

    public void Dispose()
    {
        foreach (var repo in _repos)
        {
            repo.Dispose();
        }

        try { Directory.Delete(_root, recursive: true); } catch { /* best effort */ }
    }

    private SvGameServer Started(string world, Action<GameRules>? rules = null)
    {
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, world));
        _repos.Add(repo);
        var config = new ServerConfig
        {
            WorldName = world,
            Seed = 9,
            StartPlanet = "rocky",
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
            PlaceSettlements = false,
            PlaceWrecks = false,
            PlaceBanditCamps = false,
            ViewDistanceChunks = 1,
        };
        config.Rules.PlanetEnemies = AlienActivity.Off;
        config.Rules.Bandits = AlienActivity.Off;
        config.Rules.CreatureAbundance = AlienActivity.Off;
        rules?.Invoke(config.Rules);
        var server = new SvGameServer(config, _content, new LoopbackServerTransport(new LoopbackLink()), repo);
        server.Start();
        return server;
    }

    /// <summary>A player on foot in clear air, far from any station.</summary>
    private static PlayerSession OnFoot(SvGameServer server, string name = "Body")
    {
        var s = server.AddLocalPlayer(name);
        s.State.AboardShip = false;
        s.State.Position = new Vector3f(30.5f, 120f, 30.5f);
        return s;
    }

    private void PlaceTank(SvGameServer server, PlayerState p)
        => server.World.SetBlock(new Vector3i((int)p.Position.X + 1, (int)p.Position.Y, (int)p.Position.Z), _content.GetBlock("heal_tank")!.NumericId);

    private void Install(PlayerState p, params string[] parts)
    {
        foreach (var part in parts)
        {
            p.Equipment.SetSlot((int)EquipSlots.Parse(_content.GetItem(part)!.EquipSlot)!.Value, new ItemStack(part, 1));
        }
    }

    private static int SlotOf(Inventory inv, string item)
        => Enumerable.Range(0, inv.SlotCount).First(i => inv.Slots[i] is { IsEmpty: false } s && s.Item == item);

    // ---------------- the data ----------------

    [Fact]
    public void EveryPlace_HasATierOneAndATierTwoPart_AndNoPartIsSuitGear()
    {
        var parts = _content.Items.Values.Where(i => i.Body is not null).ToList();
        Assert.Equal(17, parts.Count);
        foreach (var part in parts)
        {
            var slot = EquipSlots.Parse(part.EquipSlot);
            Assert.True(slot is { } s && EquipSlots.IsBody(s), part.Key);
            Assert.False(SuitEquipment.IsSuitGear(part), part.Key);
            Assert.Equal(1, part.MaxStack);
            Assert.Contains(part.Body!.Kind, new[] { BodyPartDefinition.Bionic, BodyPartDefinition.Cyber });
        }

        Assert.Equal(EquipSlots.Count - EquipSlots.FirstBody, BodyUpgrades.Places.Count);
        foreach (var place in BodyUpgrades.Places)
        {
            var here = parts.Where(i => EquipSlots.Parse(i.EquipSlot) == place).ToList();
            Assert.Contains(here, i => i.Body!.Tier == 1);
            Assert.Contains(here, i => i.Body!.Tier == 2);
        }

        Assert.DoesNotContain(_content.Items.Values, i => i.Body is null && EquipSlots.Parse(i.EquipSlot) is { } s && EquipSlots.IsBody(s));
    }

    [Fact]
    public void TierTwo_NeedsNoTierOnePart_AndTheSymbiosisCoreHasAWayWithoutAGiant()
    {
        foreach (var recipe in _content.Recipes.Values)
        {
            Assert.DoesNotContain(recipe.Inputs, i => _content.GetItem(i.Item)?.Body is not null);
        }

        var ways = _content.Recipes.Values.Where(r => r.Outputs.Any(o => o.Item == "symbiosis_core")).ToList();
        Assert.Equal(2, ways.Count);
        Assert.Contains(ways, r => r.Inputs.Any(i => i.Item == "guardian_giant_core"));
        Assert.Contains(ways, r => r.Inputs.All(i => i.Item != "guardian_giant_core"));
    }

    // ---------------- the formulas ----------------

    [Fact]
    public void TheFormulas_ComeOutAtTheDesignedValues()
    {
        var eq = new PlayerState().Equipment;
        void Set(string part) => eq.SetSlot((int)EquipSlots.Parse(_content.GetItem(part)!.EquipSlot)!.Value, new ItemStack(part, 1));
        BodyStats Now() => BodyUpgrades.Of(eq, _content.GetItem);

        Assert.Equal(default, Now());
        Assert.Equal(1f, BodyUpgrades.OxygenDrainFactor(null, Now()));
        Assert.Equal(1f, BodyUpgrades.CooldownFactor(null, Now()));
        Assert.Equal(1f, BodyUpgrades.StaminaDrainFactor(Now()));
        Assert.Equal(1f, BodyUpgrades.DigPaceFactor(null, Now()));
        Assert.Equal(80f, BodyUpgrades.SightRange(80f, Now()));

        Set("hyper_lung_1");
        Set("heat_skin_1");
        Set("reflex_booster_1");
        Set("synth_muscles_1");
        Set("cyber_legs_1");
        Set("eagle_eyes_1");
        var one = Now();
        Assert.Equal(0.75f, BodyUpgrades.OxygenDrainFactor(null, one), 3);
        Assert.Equal(0.7f, BodyUpgrades.ThermalPass(one, hot: true), 3);
        Assert.Equal(1f, BodyUpgrades.ThermalPass(one, hot: false), 3);
        Assert.Equal(0.9f, BodyUpgrades.CooldownFactor(null, one), 3);
        Assert.Equal(1.15f, BodyUpgrades.MeleeFactor(null, one), 3);
        Assert.Equal(1.1f, BodyUpgrades.MiningFactor(null, one), 3);
        Assert.Equal(1f / 1.1f, BodyUpgrades.DigPaceFactor(null, one), 3);
        Assert.Equal(1.4f, 1f / BodyUpgrades.StaminaDrainFactor(one), 3);
        Assert.Equal(112f, BodyUpgrades.SightRange(BodyUpgrades.PlaceFindRange, one), 2);
        Assert.Equal(8f, one.Zoom);
        Assert.Equal(80f, one.RadarRange);

        Set("toxin_filter_2"); // one place, one part: the lung is out
        Set("climate_skin_2");
        var two = Now();
        Assert.Equal(1f, BodyUpgrades.OxygenDrainFactor(null, two), 3);
        Assert.Equal(0.5f, BodyUpgrades.ToxinPass(two), 3);
        Assert.Equal(0.55f, BodyUpgrades.ThermalPass(two, hot: true), 3);
        Assert.Equal(0.55f, BodyUpgrades.ThermalPass(two, hot: false), 3);
    }

    [Fact]
    public void WithAPreparationOnTop_TheCapsHold()
    {
        var body = default(BodyStats).With(new BodyPartDefinition { Air = 0.4f, Reflex = 0.15f, Melee = 0.25f, Mining = 0.2f, NightSight = 0.6f });
        ActiveEffect[] Strong(BioEffect effect) => new[] { new ActiveEffect { Effect = effect, Level = 3, SecondsLeft = 60f } };

        foreach (var effect in Enum.GetValues<BioEffect>())
        {
            var on = Strong(effect);
            Assert.InRange(BodyUpgrades.OxygenDrainFactor(on, body), BodyUpgrades.MinOxygenDrain, 0.6001f);
            Assert.InRange(BodyUpgrades.CooldownFactor(on, body), BodyUpgrades.MinCooldown, 0.8501f);
            Assert.InRange(BodyUpgrades.MeleeFactor(on, body), 1f, 1f + BodyUpgrades.MaxStrength);
            Assert.InRange(BodyUpgrades.MiningFactor(on, body), 1f, 1f + BodyUpgrades.MaxStrength);

            // The body never makes a preparation worse than it is alone.
            Assert.True(BodyUpgrades.OxygenDrainFactor(on, body) <= PlayerEffects.OxygenDrainFactor(on) + 0.0001f);
            Assert.True(BodyUpgrades.CooldownFactor(on, body) <= PlayerEffects.CooldownFactor(on) + 0.0001f);
            Assert.True(BodyUpgrades.MeleeFactor(on, body) >= PlayerEffects.MeleeFactor(on) - 0.0001f);
            Assert.True(BodyUpgrades.MiningFactor(on, body) >= PlayerEffects.MiningFactor(on) - 0.0001f);
        }

        Assert.Equal(0.6f, BodyUpgrades.NightSight(0.3f, body));
        Assert.Equal(0.9f, BodyUpgrades.NightSight(0.9f, body));
    }

    // ---------------- where a part may be changed ----------------

    [Fact]
    public void APart_GoesInAndOut_OnlyNearAHealTank()
    {
        var server = Started("tank");
        var s = OnFoot(server);
        var p = s.State;
        p.Inventory.Add("hyper_lung_1", 1, 1);
        p.Inventory.Add("toxin_filter_1", 1, 1);
        int breathing = (int)EquipSlot.Breathing;

        server.EquipItemForTest("Body", SlotOf(p.Inventory, "hyper_lung_1"));
        Assert.Equal(0, p.Equipment.CountOf("hyper_lung_1")); // on the road: refused, nothing lost
        Assert.Equal(1, p.Inventory.CountOf("hyper_lung_1"));
        Assert.DoesNotContain(BodyUpgrades.ChangePlace, server.StationsInReachForTest(p.PlayerId).Available);

        PlaceTank(server, p);
        Assert.True(server.NearHealTankForTest(p.PlayerId));
        Assert.Contains(BodyUpgrades.ChangePlace, server.StationsInReachForTest(p.PlayerId).Available);
        server.EquipItemForTest("Body", SlotOf(p.Inventory, "hyper_lung_1"));
        Assert.Equal("hyper_lung_1", p.Equipment.Slots[breathing]!.Item);

        server.EquipItemForTest("Body", SlotOf(p.Inventory, "toxin_filter_1")); // a swap: the lung comes back
        Assert.Equal("toxin_filter_1", p.Equipment.Slots[breathing]!.Item);
        Assert.Equal(1, p.Inventory.CountOf("hyper_lung_1"));

        p.Position = new Vector3f(80.5f, 120f, 30.5f); // walk away: it stays in
        server.UnequipItemForTest("Body", breathing);
        Assert.Equal("toxin_filter_1", p.Equipment.Slots[breathing]!.Item);

        p.Position = new Vector3f(30.5f, 120f, 30.5f);
        server.UnequipItemForTest("Body", breathing);
        Assert.True(p.Equipment.Slots[breathing] is null or { IsEmpty: true });
        Assert.Equal(1, p.Inventory.CountOf("toxin_filter_1"));
    }

    [Fact]
    public void AboardTheOwnShip_TheMedbayDoes_AndCreativeChangesAnywhere()
    {
        var server = Started("medbay");
        var s = OnFoot(server);
        var p = s.State;
        p.Inventory.Add("reflex_booster_1", 1, 1);
        p.AboardShip = true;
        server.Ship.Modules.Remove(BodyUpgrades.ShipModule);
        server.EquipItemForTest("Body", SlotOf(p.Inventory, "reflex_booster_1"));
        Assert.Equal(0, p.Equipment.CountOf("reflex_booster_1"));

        server.Ship.Modules.Add(BodyUpgrades.ShipModule);
        server.EquipItemForTest("Body", SlotOf(p.Inventory, "reflex_booster_1"));
        Assert.Equal(1, p.Equipment.CountOf("reflex_booster_1"));

        var free = Started("free", r => r.GameMode = GameMode.Creative);
        var c = OnFoot(free).State;
        c.Inventory.Add("reflex_booster_1", 1, 1);
        free.EquipItemForTest("Body", SlotOf(c.Inventory, "reflex_booster_1"));
        Assert.Equal(1, c.Equipment.CountOf("reflex_booster_1"));
    }

    [Fact]
    public void TheAchievements_CountTheFirstPart_TheFullBody_AndTierTwo()
    {
        var server = Started("achv");
        var s = OnFoot(server);
        var p = s.State;
        PlaceTank(server, p);
        void Put(string part)
        {
            p.Inventory.Add(part, 1, 1);
            server.EquipItemForTest("Body", SlotOf(p.Inventory, part));
        }

        bool Has(string key) => p.Achievements.Contains(key);
        Put("night_eyes_1");
        Assert.True(Has("body_first"));
        foreach (var part in new[] { "hyper_lung_1", "heat_skin_1", "reflex_booster_2", "synth_muscles_2" })
        {
            Put(part);
        }

        Assert.False(Has("body_complete"));
        Put("cyber_legs_2");
        Assert.True(Has("body_complete"));
        Assert.False(Has("body_tier2"));
        foreach (var part in new[] { "eagle_eyes_2", "toxin_filter_2", "climate_skin_2" })
        {
            Put(part);
        }

        Assert.True(Has("body_tier2"));
    }

    [Fact]
    public void Crafting_NeverTakesAnInstalledPart()
    {
        var p = new PlayerState();
        Install(p, "hyper_lung_1");
        p.Equipment.SetSlot((int)EquipSlot.Tank, new ItemStack("oxygen_tank_1", 1));
        p.AboardShip = false;
        var pool = new MaterialPool(_content, p, new ShipState());
        Assert.Equal(1, pool.Count("oxygen_tank_1")); // #2110: a worn piece counts
        Assert.Equal(0, pool.Count("hyper_lung_1"));
    }

    // ---------------- what the parts do ----------------

    [Fact]
    public void TheLung_SavesOxygen()
    {
        float Used(params string[] parts)
        {
            var server = Started("lung" + parts.Length);
            var p = OnFoot(server).State;
            Install(p, parts);
            p.Oxygen = 90f;
            for (int i = 0; i < 50; i++)
            {
                p.Position = new Vector3f(30.5f, 120f, 30.5f);
                p.Health = 100f;
                server.Tick(0.1);
            }

            return 90f - p.Oxygen;
        }

        float without = Used();
        Assert.True(without > 0.5f, $"the bare player used {without}");
        Assert.Equal(0.6f, Used("hyper_lung_2") / without, 2);
    }

    [Fact]
    public void TheMuscles_MakeEveryBlockBreakSooner_WhichMorePowerDidNot()
    {
        // #4542: hits × pause. More power saved whole hits on hardly any block; the shorter pause works on all of them.
        var body = default(BodyStats).With(_content.GetItem("synth_muscles_1")!.Body!);
        float power = _content.GetItem("diamond_drill")!.Tool!.MiningPower;
        static int Hits(float hardness, float power) => (int)Math.Ceiling((Math.Max(0.2f, hardness) / power) - 0.0001f);
        var hard = _content.Blocks.Values.Where(b => b.Mineable && Hits(b.Hardness, power) >= 2).ToList();
        Assert.True(hard.Count > 50, $"{hard.Count} blocks take several hits");
        int byPower = hard.Count(b => Hits(b.Hardness, power * BodyUpgrades.MiningFactor(null, body)) < Hits(b.Hardness, power));
        Assert.True(byPower * 3 < hard.Count, $"{byPower} of {hard.Count}");
        Assert.InRange(BodyUpgrades.DigPaceFactor(null, body), 0.9f, 0.92f);
    }

    [Fact]
    public void TheToxinFilter_SoftensPoisonousFood_AndLeavesGoodFoodAlone()
    {
        float Harm(string world, params string[] parts)
        {
            var server = Started(world);
            var p = OnFoot(server).State;
            Install(p, parts);
            p.Health = 90f;
            p.Inventory.Add("toxic_berries", 1, 99);
            server.ConsumeItem("Body", "toxic_berries");
            return 90f - p.Health;
        }

        float plain = Harm("poison_a");
        Assert.Equal(-_content.GetItem("toxic_berries")!.ConsumeHealth, plain, 2);
        Assert.Equal(0.7f, Harm("poison_b", "toxin_filter_1") / plain, 3);
        Assert.Equal(0.5f, Harm("poison_c", "toxin_filter_2") / plain, 3);
    }

    [Fact]
    public void TheSkin_StretchesTheHeatClock_AndNotTheColdOne()
    {
        // An extreme planet's timer: base × gear × difficulty × the skin.
        var type = _content.Planets.Values.First(t => !t.Void && t.ExposureMinutesCold > 0 && t.ExposureMinutesHot > 0);
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "clock"));
        _repos.Add(repo);
        var server = new SvGameServer(
            new ServerConfig { WorldName = "clock", Seed = 5, StartPlanet = type.Key, AutoSaveIntervalMinutes = 9999, PlaceStarterShip = false },
            _content, new LoopbackServerTransport(new LoopbackLink()), repo);
        server.Start();
        var p = OnFoot(server).State;
        double hot = server.ExposureSecondsForTest(p.PlayerId, hot: true);
        double cold = server.ExposureSecondsForTest(p.PlayerId, hot: false);
        Assert.True(hot > 0 && cold > 0);

        Install(p, "heat_skin_1");
        Assert.Equal(hot / 0.7, server.ExposureSecondsForTest(p.PlayerId, hot: true), 1);
        Assert.Equal(cold, server.ExposureSecondsForTest(p.PlayerId, hot: false), 1);

        Install(p, "climate_skin_2");
        Assert.Equal(cold / 0.55, server.ExposureSecondsForTest(p.PlayerId, hot: false), 1);
    }

    [Fact]
    public void AgainstAPlayer_MusclesAndReflexes_BringNoMoreDamagePerSecond()
    {
        double Dealt(string world, string weapon, params string[] parts)
        {
            var server = Started(world, r => r.Pvp = PvpMode.On);
            var a = OnFoot(server, "Justus");
            var b = OnFoot(server, "Jonah");
            b.State.Position = new Vector3f(32.5f, 120f, 30.5f);
            Install(a.State, parts);
            a.State.Inventory.SetSlot(0, new ItemStack(weapon, 1));
            a.State.SelectedHotbarSlot = 0;
            a.State.SuitEnergy = 100f;
            server.ClearPvpProtectionForTest(a.State.PlayerId);
            server.ClearPvpProtectionForTest(b.State.PlayerId);
            b.State.Health = 100f;
            server.AttackPlayerForTest(a.State.PlayerId, b.State.PlayerId);
            return 100.0 - b.State.Health;
        }

        foreach (var weapon in new[] { "machete", "scrap_pistol" })
        {
            double plain = Dealt("duel_a_" + weapon, weapon);
            Assert.True(plain > 0, weapon + " did not hit");

            // The booster makes the hits come 15 % sooner, so each is worth 15 % less: the same damage per second.
            Assert.Equal(0.85, Dealt("duel_b_" + weapon, weapon, "synth_muscles_2", "reflex_booster_2") / plain, 3);
            Assert.Equal(1.0, Dealt("duel_c_" + weapon, weapon, "synth_muscles_2") / plain, 3);
        }
    }

    [Fact]
    public void ASave_KeepsTheInstalledParts_AndOneWithoutBodyPlacesLoads()
    {
        var p = new PlayerState { PlayerId = "veteran", Name = "Veteran" };
        TestGear.Wear(p, "helmet");
        Install(p, "climate_skin_2", "cyber_legs_1");
        var back = StateMapper.FromSnapshot(StateMapper.ToSnapshot(p));
        Assert.Equal("climate_skin_2", back.Equipment.Slots[(int)EquipSlot.Skin]!.Item);
        Assert.Equal("cyber_legs_1", back.Equipment.Slots[(int)EquipSlot.BodyLegs]!.Item);

        var old = new PlayerState { PlayerId = "old", Name = "Old", Equipment = new Inventory(12) };
        TestGear.Wear(old, "helmet");
        Assert.Equal(default, BodyUpgrades.Of(old.Equipment, _content.GetItem)); // no body place to read, no crash
        var grown = StateMapper.FromSnapshot(StateMapper.ToSnapshot(old));
        Assert.Equal(EquipSlots.Count, grown.Equipment.SlotCount);
        Assert.Equal("helmet", grown.Equipment.Slots[(int)EquipSlot.Head]!.Item);
    }
}
