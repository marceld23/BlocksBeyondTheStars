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

public sealed class GameModeTests : IDisposable
{
    private readonly string _root;
    private readonly GameContent _content;

    public GameModeTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "bbts_mode_" + Guid.NewGuid().ToString("N"));
        _content = TestContent.Shared;
    }

    [Fact]
    public void Preset_PeacefulCreative_HasExpectedRules()
    {
        var rules = ServerPresets.Get("peaceful-creative")!;
        Assert.Equal(GameMode.Creative, rules.GameMode);
        Assert.False(rules.OxygenEnabled);
        Assert.False(rules.CraftingCostsMaterials);
    }

    [Fact]
    public void SavedRules_FromBeforeTheWeaponModeRemoval_StillLoad()
    {
        // Hand weapons are part of every world; the never-enforced per-world WeaponMode switch was removed
        // (2026-09). A save that still carries the old field in its baked RulesOverride must load with its other
        // rules intact — System.Text.Json skips the unknown member.
        const string json = "{\"WorldName\":\"old\",\"RulesOverride\":{\"GameMode\":1,\"WeaponMode\":1,\"Pvp\":0}}";
        var meta = System.Text.Json.JsonSerializer.Deserialize<BlocksBeyondTheStars.Shared.State.WorldMetadata>(json)!;
        Assert.NotNull(meta.RulesOverride);
        Assert.Equal(GameMode.Creative, meta.RulesOverride!.GameMode);
    }

    [Fact]
    public void Rules_OxygenDrain_MatchesConfiguredRate()
    {
        Assert.True(new GameRules { OxygenConsumption = OxygenConsumption.Fast }.OxygenDrainPerSecond > 0);
        Assert.False(new GameRules { GameMode = GameMode.Creative }.OxygenEnabled);
        Assert.Equal(0f, new GameRules { OxygenConsumption = OxygenConsumption.Off }.OxygenDrainPerSecond);
    }

    [Fact]
    public void CreativeMode_CraftsWithoutMaterials()
    {
        using var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "cr"));
        var link = new LoopbackLink();
        using var st = new LoopbackServerTransport(link);
        using var client = new LoopbackClientTransport(link);

        var config = new ServerConfig { WorldName = "cr", Seed = 1, AutoSaveIntervalMinutes = 9999 }.Lean();
        config.Rules.GameMode = GameMode.Creative;

        var server = new SvGameServer(config, _content, st, repo);
        server.Start();
        client.Connect("loopback", 0);
        client.Send(NetCodec.Encode(new JoinRequest { ContentFingerprint = TestJoin.Fingerprint, PlayerName = "Builder" }), DeliveryMode.ReliableOrdered);
        server.Tick(0.1);

        var player = server.Sessions[1].State;
        Assert.Equal(0, player.Inventory.CountOf("iron_ore"));

        client.Send(NetCodec.Encode(new CraftIntent { RecipeKey = "iron_ingot", Count = 3 }), DeliveryMode.ReliableOrdered);
        server.Tick(0.1);

        // No materials were present, but Creative mode produces the output for free.
        Assert.Equal(6, player.Inventory.CountOf("iron_ingot")); // three crafts, two ingots each
    }

    [Fact]
    public void CreativeMode_RefusesACraftThatDoesNotFit_InsteadOfLosingIt()
    {
        // #1937: the free path added the output and reported success without asking whether it fits, so a
        // craft into a full backpack (no ship hold aboard) silently destroyed what it had just made.
        using var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "crfull"));
        var link = new LoopbackLink();
        using var st = new LoopbackServerTransport(link);
        using var client = new LoopbackClientTransport(link);

        var config = new ServerConfig { WorldName = "crfull", Seed = 1, AutoSaveIntervalMinutes = 9999 }.Lean();
        config.Rules.GameMode = GameMode.Creative;

        var server = new SvGameServer(config, _content, st, repo);
        server.Start();
        client.Connect("loopback", 0);
        client.Send(NetCodec.Encode(new JoinRequest { ContentFingerprint = TestJoin.Fingerprint, PlayerName = "Builder" }), DeliveryMode.ReliableOrdered);
        server.Tick(0.1);

        var player = server.Sessions[1].State;
        player.AboardShip = false; // no cargo hold to spill into — the backpack is the whole inventory
        for (int slot = 0; slot < player.Inventory.SlotCount; slot++)
        {
            player.Inventory.SetSlot(slot, new BlocksBeyondTheStars.Shared.State.ItemStack("stone", 999));
        }

        client.Send(NetCodec.Encode(new CraftIntent { RecipeKey = "iron_ingot", Count = 1 }), DeliveryMode.ReliableOrdered);
        server.Tick(0.1);

        Assert.Equal(0, player.Inventory.CountOf("iron_ingot"));
    }

    [Fact]
    public void SandboxMode_PersistsAcrossRestart_WithoutTheFlag()
    {
        // #662: the launcher passes --game-mode Creative only at world creation. A relaunch of the same
        // save (no flag → Survival launch default) must keep Sandbox via the baked RulesOverride.
        {
            var config = new ServerConfig { WorldName = "sandbox", Seed = 1, AutoSaveIntervalMinutes = 9999 }.Lean();
            config.ApplyCommandLine(new[] { "--game-mode", "Creative" });
            using var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "sandbox"));
            var st = new LoopbackServerTransport(new LoopbackLink());
            var server = new SvGameServer(config, _content, st, repo);
            server.Start();
            Assert.Equal(GameMode.Creative, server.Metadata.RulesOverride!.GameMode);
            repo.Flush();
        }

        {
            var config = new ServerConfig { WorldName = "sandbox", Seed = 1, AutoSaveIntervalMinutes = 9999 }.Lean();
            using var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "sandbox"));
            var st = new LoopbackServerTransport(new LoopbackLink());
            var server = new SvGameServer(config, _content, st, repo);
            server.Start();

            // The save's baked rules win over the flag-less launch default: still Sandbox, crafting free.
            Assert.Equal(GameMode.Creative, server.Metadata.RulesOverride!.GameMode);
            Assert.False(server.Metadata.RulesOverride.CraftingCostsMaterials);
        }
    }

    [Fact]
    public void ServerRules_AreSentOnJoin()
    {
        using var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "rules"));
        var link = new LoopbackLink();
        using var st = new LoopbackServerTransport(link);
        using var client = new LoopbackClientTransport(link);

        ServerRules? received = null;
        client.PayloadReceived += p => { if (NetCodec.Decode(p) is ServerRules r) received = r; };

        var config = new ServerConfig { WorldName = "rules", Seed = 1, AutoSaveIntervalMinutes = 9999 }.Lean();
        config.Rules = ServerPresets.Get("coop-survival")!;

        var server = new SvGameServer(config, _content, st, repo);
        server.Start();
        client.Connect("loopback", 0);
        client.Send(NetCodec.Encode(new JoinRequest { ContentFingerprint = TestJoin.Fingerprint, PlayerName = "Pilot" }), DeliveryMode.ReliableOrdered);
        server.Tick(0.1);
        client.Poll();

        Assert.NotNull(received);
        Assert.Equal("Survival", received!.GameMode);
        Assert.True(received.OxygenEnabled);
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
