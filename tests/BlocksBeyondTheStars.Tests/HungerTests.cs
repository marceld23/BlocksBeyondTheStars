// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// Hunger / eating survival loop: hunger drains outside the ship, starves health at 0, is sated
/// aboard the ship, and is refilled by eating food (creature meat) or edible plants (berries).
/// </summary>
public sealed class HungerTests : IDisposable
{
    private readonly string _root;
    private readonly GameContent _content;

    public HungerTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "bbts_hunger_" + Guid.NewGuid().ToString("N"));
        _content = TestContent.Shared;
    }

    private SvGameServer Started(out SqliteWorldRepository repo, bool hungerHurts = true)
    {
        repo = new SqliteWorldRepository(new SaveGamePaths(_root, "hunger"));
        var st = new LoopbackServerTransport(new LoopbackLink());
        var config = new ServerConfig
        {
            WorldName = "hunger",
            Seed = 99,
            StartPlanet = "rocky",
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
        };
        config.Rules.HungerHurts = hungerHurts;
        var server = new SvGameServer(config, _content, st, repo);
        server.Start();
        return server;
    }

    /// <summary>Resets a fresh player's starter food to empty so a test can establish its own precondition.
    /// The starter kit now seeds berries + pre-loaded dispenser rations (option A of the starvation fix), which
    /// would otherwise auto-feed and mask the bare hunger mechanics these tests exercise.</summary>
    private static void ClearStarterFood(BlocksBeyondTheStars.Shared.State.PlayerState s)
    {
        for (int i = 0; i < s.RationStore.SlotCount; i++)
        {
            s.RationStore.SetSlot(i, null);
        }

        s.Inventory.Remove("berries", s.Inventory.CountOf("berries"));
        s.Inventory.Remove("emergency_ration", s.Inventory.CountOf("emergency_ration"));
    }

    [Fact]
    public void Rule_HungerEnabled_OnlyInSurvival()
    {
        Assert.True(new GameRules { GameMode = GameMode.Survival, HungerConsumption = HungerConsumption.Normal }.HungerEnabled);
        Assert.False(new GameRules { GameMode = GameMode.Creative, HungerConsumption = HungerConsumption.Normal }.HungerEnabled);
        Assert.False(new GameRules { GameMode = GameMode.Survival, HungerConsumption = HungerConsumption.Off }.HungerEnabled);
    }

    [Fact]
    public void Rule_HungerDrain_ScalesWithTier()
    {
        // Softened + tiered after Severin playtest #2: Off never drains; Slow < Normal < Fast; and Normal is the
        // eased 0.3/s (a full 100 bar lasts ~333s on foot, up from the old flat 0.5/s ~200s).
        Assert.Equal(0f, new GameRules { HungerConsumption = HungerConsumption.Off }.HungerDrainPerSecond);
        Assert.Equal(0.18f, new GameRules { HungerConsumption = HungerConsumption.Slow }.HungerDrainPerSecond);
        Assert.Equal(0.3f, new GameRules { HungerConsumption = HungerConsumption.Normal }.HungerDrainPerSecond);
        Assert.Equal(0.5f, new GameRules { HungerConsumption = HungerConsumption.Fast }.HungerDrainPerSecond);
    }

    [Fact]
    public void Hunger_DrainsOutsideShip()
    {
        var server = Started(out var repo);
        using (repo)
        {
            var p = server.AddLocalPlayer("Wanderer");
            p.State.AboardShip = false;
            p.State.Position = new Vector3f(0, 64, 0);

            server.Tick(10.0);
            Assert.True(p.State.Hunger < 100f, "Hunger should drain outside the ship.");
        }
    }

    [Fact]
    public void Hunger_DoesNotDrainAboardShip()
    {
        var server = Started(out var repo);
        using (repo)
        {
            var p = server.AddLocalPlayer("Pilot");
            p.State.AboardShip = true; // life support — sated (no stamped ship, so UpdateAboard won't override)

            server.Tick(10.0);
            Assert.Equal(100f, p.State.Hunger);
        }
    }

    [Fact]
    public void Starvation_DamagesHealth_WhenHungerEmpty()
    {
        var server = Started(out var repo);
        using (repo)
        {
            var p = server.AddLocalPlayer("Starving");
            ClearStarterFood(p.State); // no fallback rations — we want the empty-hunger health drain itself
            p.State.AboardShip = false;
            p.State.Position = new Vector3f(0, 64, 0);
            p.State.Hunger = 0f;
            p.State.Health = 100f;

            server.Tick(5.0);
            Assert.True(p.State.Health < 100f, "Empty hunger should cost health.");
        }
    }

    /// <summary>#4834: in an Adventure world the bar runs down to nothing and nothing happens.</summary>
    [Fact]
    public void AnEmptyStomach_DoesNoHarm_InAnAdventureWorld()
    {
        var server = Started(out var repo, hungerHurts: false);
        using (repo)
        {
            var p = server.AddLocalPlayer("Adventurer");
            ClearStarterFood(p.State);
            p.State.AboardShip = false;
            p.State.Position = new Vector3f(0, 64, 0);
            p.State.Hunger = 1f;
            p.State.Health = 80f;

            for (int i = 0; i < 6; i++)
            {
                p.State.Oxygen = 100f;
                server.Tick(1.0);
            }

            Assert.Equal(0f, p.State.Hunger);
            Assert.Equal(80f, p.State.Health);
        }
    }

    /// <summary>#4847: the state update says when hunger alone took the health, and not when anything else did too.</summary>
    [Fact]
    public void TheStateUpdate_TellsHungerAloneFromHungerWithAFall()
    {
        var transport = new RecordingTransport();
        using var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "hunger_cause"));
        var config = new ServerConfig { WorldName = "hunger_cause", Seed = 99, StartPlanet = "rocky", AutoSaveIntervalMinutes = 9999, PlaceStarterShip = false };
        var server = new SvGameServer(config, _content, transport, repo);
        server.Start();
        var p = server.AddLocalPlayer("Starving");
        ClearStarterFood(p.State);
        p.State.AboardShip = false;
        p.State.Position = new Vector3f(0, 64, 0);

        PlayerStateUpdate Next(float hunger, float otherHurt, float health = 80f)
        {
            p.State.Hunger = hunger;
            p.State.Oxygen = 100f;
            p.State.Health = health;
            if (otherHurt > 0f)
            {
                server.HurtForTest("Starving", otherHurt);
            }

            transport.Sent.Clear();
            server.Tick(1.0);
            return transport.Sent.Select(s => s.Msg).OfType<PlayerStateUpdate>().First();
        }

        Next(100f, 0f); // whatever the start brought is told with the first update
        Assert.False(Next(100f, 0f, health: 60f).HurtByHungerOnly); // an update goes out only when a vital moved
        Assert.True(Next(0f, 0f).HurtByHungerOnly);
        Assert.False(Next(0f, 4f).HurtByHungerOnly);
        Assert.True(Next(0f, 0f).HurtByHungerOnly); // the fall is forgotten with the update that told it
        Assert.False(Next(100f, 4f).HurtByHungerOnly);
    }

    [Fact]
    public void EatingMeat_RestoresHunger()
    {
        var server = Started(out var repo);
        using (repo)
        {
            var p = server.AddLocalPlayer("Eater");
            p.State.Hunger = 40f;
            p.State.Inventory.Add("creature_meat", 1, 20);

            server.ConsumeItem("Eater", "creature_meat"); // +30 hunger
            Assert.Equal(70f, p.State.Hunger);
        }
    }

    [Fact]
    public void EatingBerries_FromPlants_RestoresHunger()
    {
        var server = Started(out var repo);
        using (repo)
        {
            var p = server.AddLocalPlayer("Forager");
            p.State.Hunger = 40f;
            p.State.Inventory.Add("berries", 1, 20);

            server.ConsumeItem("Forager", "berries"); // +18 hunger
            Assert.Equal(58f, p.State.Hunger);
        }
    }

    [Fact]
    public void EmergencyRation_AutoFeeds_WhenHungerLow()
    {
        var server = Started(out var repo);
        using (repo)
        {
            var p = server.AddLocalPlayer("Starver");
            ClearStarterFood(p.State); // start empty so the loose inventory ration is the only food
            p.State.AboardShip = false;
            p.State.Position = new Vector3f(0, 64, 0);
            p.State.Hunger = 10f; // below the auto-feed threshold
            p.State.Inventory.Add("emergency_ration", 1, 20);

            server.Tick(1.0);

            Assert.Equal(0, p.State.Inventory.CountOf("emergency_ration")); // ration consumed
            Assert.True(p.State.Hunger > 40f, "Eating the ration should top up hunger.");
        }
    }

    [Fact]
    public void NoRation_NoAutoFeed()
    {
        var server = Started(out var repo);
        using (repo)
        {
            var p = server.AddLocalPlayer("Starver");
            ClearStarterFood(p.State); // genuinely nothing to eat — neither dispenser nor loose ration
            p.State.AboardShip = false;
            p.State.Position = new Vector3f(0, 64, 0);
            p.State.Hunger = 10f;

            server.Tick(1.0);
            Assert.True(p.State.Hunger <= 10f); // still hungry, nothing to eat
        }
    }

    [Fact]
    public void EmergencyRation_NotEaten_WhenHungerHigh()
    {
        var server = Started(out var repo);
        using (repo)
        {
            var p = server.AddLocalPlayer("Fed");
            p.State.AboardShip = false;
            p.State.Position = new Vector3f(0, 64, 0);
            p.State.Hunger = 80f; // well above the threshold
            p.State.Inventory.Add("emergency_ration", 1, 20);

            server.Tick(1.0);
            Assert.Equal(1, p.State.Inventory.CountOf("emergency_ration")); // not consumed
        }
    }

    [Fact]
    public void RationDispenser_LoadsFood_AndAutoFeedsFromIt()
    {
        var server = Started(out var repo);
        using (repo)
        {
            var p = server.AddLocalPlayer("Spacer");
            ClearStarterFood(p.State); // empty dispenser + no starter berries, so we control exactly what's stocked
            p.State.AboardShip = false;
            p.State.Position = new Vector3f(0, 64, 0);
            p.State.Inventory.Add("berries", 3, 20);

            server.LoadRation("Spacer", "berries", 3); // stock the dispenser
            Assert.Equal(0, p.State.Inventory.CountOf("berries"));
            Assert.Equal(3, p.State.RationStore.CountOf("berries"));

            p.State.Hunger = 10f; // low → the dispenser should feed
            server.Tick(1.0);

            Assert.Equal(2, p.State.RationStore.CountOf("berries")); // one dispensed
            Assert.True(p.State.Hunger > 18f, "Dispenser food should top up hunger.");
        }
    }

    [Fact]
    public void RationDispenser_RejectsNonFood()
    {
        var server = Started(out var repo);
        using (repo)
        {
            var p = server.AddLocalPlayer("Spacer");
            p.State.Inventory.Add("iron_ore", 5, 99);

            server.LoadRation("Spacer", "iron_ore", 5);

            Assert.Equal(5, p.State.Inventory.CountOf("iron_ore")); // not moved
            Assert.Equal(0, p.State.RationStore.CountOf("iron_ore"));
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
