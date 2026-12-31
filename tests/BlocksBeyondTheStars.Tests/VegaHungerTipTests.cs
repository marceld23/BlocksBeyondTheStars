// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// VEGA's hunger tip (#2560): Screelit starved with two pieces of creature meat in his quick-bar while VEGA told him where
/// food grows. With something edible in the pockets the tip names it and the key that eats it; an empty pocket — or
/// only toxic food — keeps the old line. Same tip, same pacing: only the line differs.
/// </summary>
public sealed class VegaHungerTipTests : IDisposable
{
    private readonly string _root;
    private readonly GameContent _content;

    public VegaHungerTipTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "bbts_vegahunger_" + Guid.NewGuid().ToString("N"));
        _content = TestContent.Shared;
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { /* best effort */ }
    }

    /// <summary>Joins a German-speaking player over the loopback, skips the basic training, empties the pockets (the
    /// starter kit carries berries) and fills them with <paramref name="pocket"/>, then lets them go hungry on foot for a
    /// few advisor seconds. Returns every VEGA line the client received.</summary>
    private List<ShipAiLine> HungryWith(string world, params string[] pocket) => LowOn(world, hunger: 10f, energy: 100f, pocket);

    private List<ShipAiLine> LowOn(string world, float hunger, float energy, params string[] pocket) => LowOn(world, hunger, energy, hungerHurts: true, seconds: 3, pocket);

    private List<ShipAiLine> LowOn(string world, float hunger, float energy, bool hungerHurts, int seconds, string[] pocket)
    {
        using var repo = new SqliteWorldRepository(new SaveGamePaths(_root, world));
        var link = new LoopbackLink();
        using var st = new LoopbackServerTransport(link);
        using var client = new LoopbackClientTransport(link);
        var lines = new List<ShipAiLine>();
        client.PayloadReceived += payload =>
        {
            if (NetCodec.Decode(payload) is ShipAiLine l)
            {
                lines.Add(l);
            }
        };

        var config = new ServerConfig
        {
            WorldName = world,
            Seed = 123456,
            StartPlanet = "rocky",
            AutoSaveIntervalMinutes = 9999,
            ViewDistanceChunks = 1,
            PlaceStarterShip = false,
        }.Lean();
        config.Rules.HungerHurts = hungerHurts;
        var server = new SvGameServer(config, _content, st, repo);
        server.Start();

        client.Connect("loopback", 0);
        client.Send(NetCodec.Encode(new JoinRequest
        {
            ContentFingerprint = TestJoin.Fingerprint,
            PlayerName = "Screelit",
            Locale = "de",
            Features = new[] { ClientFeatures.Packs1 },
        }), DeliveryMode.ReliableOrdered);
        server.Tick(0.1);
        client.Send(NetCodec.Encode(new SkipOnboardingIntent()), DeliveryMode.ReliableOrdered);
        server.Tick(0.1);
        client.Poll();

        var p = server.Sessions.Values.Single(s => s.State.Name == "Screelit").State;
        p.AboardShip = false;
        for (int i = 0; i < p.Inventory.SlotCount; i++)
        {
            p.Inventory.SetSlot(i, null);
        }

        foreach (string item in pocket)
        {
            p.Inventory.Add(item, 2, 20);
        }

        lines.Clear();
        for (int i = 0; i < seconds; i++)
        {
            p.Hunger = hunger; // the stomach (or the suit) stays empty, nothing else goes wrong
            p.SuitEnergy = energy;
            p.Health = 100f;
            p.Oxygen = 100f;
            server.Tick(1.0);
        }

        client.Poll();
        return lines;
    }

    [Fact]
    public void HungryWithMeatInThePocket_VegaNamesTheMeatAndTheKeyThatEatsIt()
    {
        var lines = HungryWith("vh_meat", "creature_meat");

        var line = Assert.Single(lines, l => l.LineKey.StartsWith("vega.hint.hunger", StringComparison.Ordinal));
        Assert.Equal("vega.hint.hunger_food", line.LineKey);
        Assert.Equal(TestLocales.Load("de")["item.creature_meat.name"], line.LineArg); // in the player's own language
    }

    [Fact]
    public void HungryWithAnEmptyPocket_OrOnlyToxicFood_VegaKeepsTheOldLine()
    {
        var empty = HungryWith("vh_empty");
        var line = Assert.Single(empty, l => l.LineKey.StartsWith("vega.hint.hunger", StringComparison.Ordinal));
        Assert.Equal("vega.hint.hunger", line.LineKey);
        Assert.Equal(string.Empty, line.LineArg);

        // Toxic berries fill a little too — but VEGA never tells a starving child to eat them.
        var toxic = HungryWith("vh_toxic", "toxic_berries");
        Assert.Equal("vega.hint.hunger", Assert.Single(toxic, l => l.LineKey.StartsWith("vega.hint.hunger", StringComparison.Ordinal)).LineKey);
    }

    /// <summary>#4834: in an Adventure world nobody is told to eat. VEGA says once that an empty stomach does no harm.</summary>
    [Fact]
    public void WhereAnEmptyStomachDoesNoHarm_VegaSaysThat_AndNothingAboutStarving()
    {
        foreach (var (world, pocket) in new[] { ("vh_adv_meat", new[] { "creature_meat" }), ("vh_adv_empty", Array.Empty<string>()) })
        {
            // No warning, so it waits for its turn like every other tip: past the quiet first minute, one line per two minutes.
            var lines = LowOn(world, hunger: 10f, energy: 100f, hungerHurts: false, seconds: 400, pocket);
            Assert.Equal("vega.hint.hunger_harmless", Assert.Single(lines, l => l.LineKey.StartsWith("vega.hint.hunger", StringComparison.Ordinal)).LineKey);
            Assert.DoesNotContain(lines, l => l.LineKey == "vega.hint.eat_now");
        }
    }

    /// <summary>#4187: with a drink first in the pockets VEGA says "drink", not "eat" — same tip, same pacing.</summary>
    [Fact]
    public void HungryWithJuiceInThePocket_VegaNamesItAndSaysDrink()
    {
        var lines = HungryWith("vh_juice", "berry_juice");

        var line = Assert.Single(lines, l => l.LineKey.StartsWith("vega.hint.hunger", StringComparison.Ordinal));
        Assert.Equal("vega.hint.hunger_drink", line.LineKey);
        Assert.Equal(TestLocales.Load("de")["item.berry_juice.name"], line.LineArg);
    }

    /// <summary>#4574: the same for an empty suit — a carried energy cell is named, without one the old line stays.</summary>
    [Fact]
    public void AnEmptySuitWithACellInThePocket_VegaNamesTheCell()
    {
        var line = Assert.Single(LowOn("vh_cell", 100f, 5f, "energy_cell_1"), l => l.LineKey.StartsWith("vega.hint.energy", StringComparison.Ordinal));
        Assert.Equal("vega.hint.energy_cell", line.LineKey);
        Assert.Equal(TestLocales.Load("de")["item.energy_cell_1.name"], line.LineArg);

        line = Assert.Single(LowOn("vh_nocell", 100f, 5f, "berries"), l => l.LineKey.StartsWith("vega.hint.energy", StringComparison.Ordinal));
        Assert.Equal("vega.hint.energy", line.LineKey);
        Assert.Equal(string.Empty, line.LineArg);
    }

    [Theory]
    [InlineData("vega.hint.hunger_food")]
    [InlineData("vega.hint.hunger_drink")]
    public void TheFoodLine_ExistsInBothLanguages_AndNamesTheEatKey(string key)
    {
        foreach (string code in new[] { "en", "de" })
        {
            string text = TestLocales.Load(code)[key];
            Assert.Contains("{0}", text);
            Assert.Contains("{key:Place}", text); // the held consumable is eaten or drunk with the place action (right-click)
        }
    }
}
