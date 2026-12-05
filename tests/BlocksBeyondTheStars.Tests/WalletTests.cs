// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The wallet (#4227, docs/developer/ECONOMY.md): a new character starts with the starting balance; the balance is saved
/// with the player; a character saved before the currency gets the starting balance exactly once; only its owner is ever
/// sent it; death and a bandit hold-up never touch it; the admin command <c>give_credits</c> adds, takes away (never below
/// 0) and sets it, behind the same gate as <c>give_item</c>.
/// </summary>
public sealed class WalletTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_wallet_" + Guid.NewGuid().ToString("N"));
    private readonly GameContent _content = ContentLoader.LoadFromDirectory(TestPaths.DataDir());

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }
        catch
        {
            // best-effort temp cleanup
        }
    }

    private int Start => _content.Market.Rules.StartingCredits;

    private SvGameServer Started(string world, RecordingTransport transport, out SqliteWorldRepository repo, Action<ServerConfig>? configure = null)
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
            PlaceBanditCamps = false,
            ViewDistanceChunks = 1,
            Rules = new GameRules { AdminCheats = true, AllowCheatsInSurvival = true },
        };
        config.Rules.PlanetEnemies = AlienActivity.Off;
        configure?.Invoke(config);
        var server = new SvGameServer(config, _content, transport, repo);
        server.Start();
        return server;
    }

    private static PlayerSession OnFoot(SvGameServer server, string name, bool admin = false)
    {
        var s = server.AddLocalPlayer(name);
        s.State.Role = admin ? PlayerRole.WorldAdmin : PlayerRole.Player;
        s.State.AboardShip = false;
        return s;
    }

    // ---------------- Starting balance, save and load ----------------

    [Fact]
    public void ANewCharacter_StartsWithTheStartingBalance()
    {
        var server = Started("new", new RecordingTransport(), out var repo);
        using (repo)
        {
            Assert.True(Start > 0);
            var p = OnFoot(server, "Newbie");
            Assert.Equal(Start, p.State.Credits);
            Assert.Equal(Start, server.CreditsForTest("Newbie"));
            server.Stop();
        }
    }

    [Fact]
    public void TheBalance_SurvivesSaveAndLoad()
    {
        var server = Started("saveload", new RecordingTransport(), out var repo);
        using (repo)
        {
            OnFoot(server, "Saver");
            server.SetCreditsForTest("Saver", 345);
            server.DisconnectLocalPlayerForTest("Saver");
            Assert.Equal(345, repo.LoadPlayer("Saver")!.Credits);

            var again = server.AddLocalPlayer("Saver");
            Assert.Equal(345, again.State.Credits);
            server.Stop();
        }
    }

    /// <summary>A save from before the currency has no <c>Credits</c> at all: the record reads as "no wallet".</summary>
    [Fact]
    public void ASnapshotWithoutCredits_ReadsAsNoWallet()
    {
        var options = new JsonSerializerOptions();
        var state = new PlayerState { PlayerId = "Old", Name = "Old", Credits = 55 };
        var node = JsonNode.Parse(JsonSerializer.Serialize(StateMapper.ToSnapshot(state), options))!.AsObject();
        Assert.True(node.Remove("Credits"), "the snapshot names its wallet 'Credits' — update this test if it moved");

        var loaded = StateMapper.PlayerFromJson(node.ToJsonString(), "Old", options);

        Assert.Equal(PlayerState.NoWallet, loaded.Credits);
    }

    [Fact]
    public void ACharacterFromBeforeTheCurrency_GetsTheStartingBalance_ExactlyOnce()
    {
        var server = Started("oldsave", new RecordingTransport(), out var repo);
        using (repo)
        {
            OnFoot(server, "Veteran");
            server.DisconnectLocalPlayerForTest("Veteran");
            var old = repo.LoadPlayer("Veteran")!;
            old.Credits = PlayerState.NoWallet; // written as a record without a wallet (Credits: null)
            repo.SavePlayer(old);
            Assert.Equal(PlayerState.NoWallet, repo.LoadPlayer("Veteran")!.Credits);

            var first = server.AddLocalPlayer("Veteran");
            Assert.Equal(Start, first.State.Credits);
            server.SetCreditsForTest("Veteran", Start - 30); // spends some
            server.DisconnectLocalPlayerForTest("Veteran");

            var second = server.AddLocalPlayer("Veteran");
            Assert.Equal(Start - 30, second.State.Credits); // no second gift
            server.Stop();
        }
    }

    // ---------------- Only the owner is sent it ----------------

    [Fact]
    public void TheInventoryUpdate_CarriesTheBalance_ToItsOwnerOnly()
    {
        var t = new RecordingTransport();
        var server = Started("owner", t, out var repo);
        using (repo)
        {
            var alice = OnFoot(server, "Alice", admin: true);
            var bob = OnFoot(server, "Bob");
            server.SetCreditsForTest("Alice", 770);
            int before = t.Sent.Count;

            server.HandleForTest(alice, new AdminCommandIntent { Command = "give_credits", IntArg = 7 });

            var sent = t.Sent.Skip(before).ToList();
            var mine = sent.Where(x => x.Conn == alice.ConnectionId).Select(x => x.Msg).OfType<InventoryUpdate>().ToList();
            Assert.NotEmpty(mine);
            Assert.Equal(777, mine[^1].Credits);
            Assert.DoesNotContain(t.Sent, x => x.Conn != alice.ConnectionId && x.Msg is InventoryUpdate u && u.Credits == 777);
            Assert.DoesNotContain(t.Sent, x => x.Conn == int.MinValue && x.Msg is InventoryUpdate);
            Assert.NotEqual(bob.ConnectionId, alice.ConnectionId);
            server.Stop();
        }
    }

    /// <summary>What other players are sent about a player (presence, state, appearance) has no credits field — and only
    /// the owner's own messages, the trade window, the market and the missions name credits at all.</summary>
    [Fact]
    public void NoMessageAboutAnotherPlayer_HasACreditsField()
    {
        Assert.DoesNotContain(typeof(PlayerPresence).GetProperties(), p => p.Name.Contains("Credit", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(typeof(PlayerStateUpdate).GetProperties(), p => p.Name.Contains("Credit", StringComparison.OrdinalIgnoreCase));

        var allowed = new HashSet<string>(StringComparer.Ordinal)
        {
            nameof(InventoryUpdate), // the owner's own
            nameof(TradeUpdate), // my wallet and the two offers — each side gets its own
            nameof(TradeCreditsIntent),
            nameof(CreateMissionIntent),
            nameof(NetMission),
            nameof(MissionResult),
        };
        var carriers = typeof(InventoryUpdate).Assembly.GetTypes()
            .Where(type => type.Namespace == typeof(InventoryUpdate).Namespace)
            .Where(type => !type.Name.StartsWith("Market", StringComparison.Ordinal)) // the vendor screen: the asking player's own
            .Where(type => type.GetProperties().Any(p => p.Name.Contains("Credit", StringComparison.OrdinalIgnoreCase)))
            .Select(type => type.Name)
            .Where(name => !allowed.Contains(name))
            .ToList();

        Assert.True(carriers.Count == 0, "These messages carry credits — make sure only the owner is sent them, then list them here: "
            + string.Join(", ", carriers));
    }

    // ---------------- Never lost ----------------

    [Fact]
    public void Dying_AndStartingAgain_LeavesTheWalletAlone()
    {
        var server = Started("death", new RecordingTransport(), out var repo, c => c.Rules.DeathPenalty = DeathPenalty.Hard);
        using (repo)
        {
            var p = OnFoot(server, "Faller");
            p.State.Position = new Vector3f(300f, 120, 0);
            p.State.Inventory.Add("iron_ore", 20, 99);
            server.SetCreditsForTest("Faller", 250);

            server.KillPlayerForTest("Faller");

            Assert.Equal(250, server.CreditsForTest("Faller"));
            server.Stop();
        }
    }

    [Fact]
    public void ABanditHoldUp_TakesItems_NeverCredits()
    {
        var server = Started("holdup", new RecordingTransport(), out var repo, c => c.Rules.Bandits = AlienActivity.Normal);
        using (repo)
        {
            var p = OnFoot(server, "Mark");
            var inv = p.State.Inventory;
            for (int i = 0; i < inv.SlotCount; i++)
            {
                inv.SetSlot(i, null);
            }

            inv.SetSlot(0, new ItemStack("iron_ore", 100));
            server.SetCreditsForTest("Mark", 500);
            server.SpawnBanditAtForTest(new Vector3f(p.State.Position.X + 3f, p.State.Position.Y, p.State.Position.Z + 3f), "Mark");
            server.Tick(0.1);
            Assert.NotEqual(0, server.PendingBanditDemandIdForTest("Mark"));
            Assert.DoesNotContain(server.PendingBanditDemandItemsForTest("Mark"), i => i.Item.Contains("credit", StringComparison.OrdinalIgnoreCase));

            server.RespondBanditDemandForTest("Mark", comply: true);

            Assert.True(inv.CountOf("iron_ore") < 100); // the goods went
            Assert.Equal(500, server.CreditsForTest("Mark")); // the wallet did not
            server.Stop();
        }
    }

    // ---------------- The admin command ----------------

    private static List<(int Conn, object Msg)> Run(SvGameServer server, RecordingTransport t, PlayerSession who, int amount, string? target, string? mode = null)
    {
        int before = t.Sent.Count;
        server.HandleForTest(who, new AdminCommandIntent { Command = "give_credits", IntArg = amount, TargetPlayer = target, StringArg = mode });
        return t.Sent.Skip(before).ToList();
    }

    private static List<string> Refusals(List<(int Conn, object Msg)> sent, PlayerSession who)
        => sent.Where(s => s.Conn == who.ConnectionId).Select(s => s.Msg).OfType<ActionRejected>().Select(r => r.Reason).ToList();

    [Fact]
    public void GiveCredits_Adds_TakesAway_NeverBelowZero_AndSets()
    {
        var t = new RecordingTransport();
        var server = Started("admin_give", t, out var repo);
        using (repo)
        {
            var admin = OnFoot(server, "Admin", admin: true);
            OnFoot(server, "Kid");

            Run(server, t, admin, 50, "Kid");
            Assert.Equal(Start + 50, server.CreditsForTest("Kid"));

            Run(server, t, admin, -20, "Kid");
            Assert.Equal(Start + 30, server.CreditsForTest("Kid"));

            Run(server, t, admin, -100_000, "Kid");
            Assert.Equal(0, server.CreditsForTest("Kid")); // never below 0

            Run(server, t, admin, 1234, "Kid", "set");
            Assert.Equal(1234, server.CreditsForTest("Kid"));

            Run(server, t, admin, int.MaxValue, "Kid");
            Assert.Equal(SvGameServer.MaxCredits, server.CreditsForTest("Kid")); // clamped

            var own = Run(server, t, admin, 5, null); // no target: the admin's own wallet, like /give
            Assert.Equal(Start + 5, server.CreditsForTest("Admin"));
            Assert.Empty(Refusals(own, admin));
            Assert.Contains(own, x => x.Conn == admin.ConnectionId && x.Msg is ServerMessage);
            server.Stop();
        }
    }

    [Fact]
    public void GiveCredits_UnknownPlayer_IsRefused()
    {
        var t = new RecordingTransport();
        var server = Started("admin_unknown", t, out var repo);
        using (repo)
        {
            var admin = OnFoot(server, "Admin", admin: true);

            var sent = Run(server, t, admin, 50, "Nobody");

            Assert.Equal("@srv.admin.no_target", Assert.Single(Refusals(sent, admin)));
            Assert.Equal(Start, server.CreditsForTest("Admin"));
            server.Stop();
        }
    }

    [Fact]
    public void GiveCredits_SitsBehindTheCheatGate_LikeGiveItem()
    {
        var t = new RecordingTransport();
        var server = Started("admin_gate", t, out var repo, c => c.Rules = new GameRules { AdminCheats = false });
        using (repo)
        {
            var admin = OnFoot(server, "Admin", admin: true);
            var guest = OnFoot(server, "Guest");

            Assert.Equal("@srv.admin.cheats_disabled", Assert.Single(Refusals(Run(server, t, admin, 50, "Guest"), admin)));
            Assert.Equal("@srv.admin.not_admin", Assert.Single(Refusals(Run(server, t, guest, 50, null), guest)));
            Assert.Equal(Start, server.CreditsForTest("Guest"));
            var gates = SvGameServer.AdminCommandTableForTest().ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal);
            Assert.Equal(gates["give_item"], gates["give_credits"]);
            server.Stop();
        }
    }
}
