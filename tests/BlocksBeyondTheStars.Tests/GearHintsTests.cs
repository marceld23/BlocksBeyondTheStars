// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Localization;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.Story;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// Better gear (#4827, #4829): how good a drill or a weapon is comes from the item data (<see cref="GearRules"/>); VEGA names
/// the first better weapon once, after the first fights and in a quiet moment; of several possible blueprints she names the
/// drill first, then the weapon, then the ship's; and the training's iron steps add up with the workshop's recipes. (The
/// radar scanner's hint is tested with the blows, in <see cref="AttackerDirectionTests"/>.)
/// </summary>
public sealed class GearHintsTests : IDisposable
{
    private const string Tutorial = SvGameServer.OfficialTutorialPackId;
    private const string WeaponLine = "vega.hint." + SvGameServer.BetterWeaponTip;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_gear_" + Guid.NewGuid().ToString("N"));
    private readonly GameContent _content = TestContent.Shared;
    private readonly List<SqliteWorldRepository> _repos = new();

    public void Dispose()
    {
        foreach (var repo in _repos)
        {
            try { repo.Dispose(); } catch { /* best effort */ }
        }

        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_root, recursive: true); } catch { /* best-effort temp cleanup */ }
    }

    private (SvGameServer Server, RecordingTransport Transport) World(string world, Action<ServerConfig>? configure = null)
    {
        var transport = new RecordingTransport();
        var config = new ServerConfig
        {
            WorldName = world,
            Seed = 4242,
            StartPlanet = "rocky",
            AutoSaveIntervalMinutes = 9999,
            ViewDistanceChunks = 1,
            PlaceStarterShip = false,
            PlaceSettlements = false,
            PlaceWrecks = false,
            PlaceFactories = false,
            PlaceBanditCamps = false,
        };
        config.Rules.StoryId = StoryRegistry.NoneStoryId;
        config.Rules.PlanetEnemies = AlienActivity.Off;
        config.Rules.CreatureAbundance = AlienActivity.Off;
        configure?.Invoke(config);
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, world));
        _repos.Add(repo);
        var server = new SvGameServer(config, _content, transport, repo);
        server.Start();
        return (server, transport);
    }

    /// <summary>A player on foot who crafted something and won <paramref name="wins"/> fights — in the middle of the basic
    /// training, like most new players at that point.</summary>
    private static PlayerSession Fighter(SvGameServer server, int wins = SvGameServer.BetterWeaponAfterWins)
    {
        var p = server.AddLocalPlayer("Verena");
        p.State.AboardShip = false;
        p.State.Position = new Vector3f(0.5f, 120f, 0.5f);
        p.State.AchievementCounters[AchievementCounters.CraftAny] = 1;
        p.State.AchievementCounters[AchievementCounters.Defeat] = wins;
        return p;
    }

    private static bool WeaponTipFits(SvGameServer server, PlayerSession p)
        => server.VegaTipCandidatesForTest(p.State.PlayerId).Candidates.Contains(SvGameServer.BetterWeaponTip);

    // ---------------- Drills and weapons, compared through the data ----------------

    [Fact]
    public void ADrillsTier_ComesFromTheItemData()
    {
        Assert.Equal(GearRules.BetterDrillTier, _content.GetItem("titanium_drill")!.Tool!.Tier);
        Assert.Equal(GearRules.BetterDrillTier, _content.GetBlock("titanium_ore")!.MinToolTier);
        Assert.True(GearRules.IsDrillOfTier(_content.GetItem("titanium_drill")));
        Assert.True(GearRules.IsDrillOfTier(_content.GetItem("diamond_drill")));
        Assert.False(GearRules.IsDrillOfTier(_content.GetItem("basic_drill")));
        Assert.False(GearRules.IsDrillOfTier(_content.GetItem("vibro_knife"))); // tier 2, but no drill
        Assert.False(GearRules.IsDrillOfTier(null));

        var bag = new Inventory(4);
        Assert.False(GearRules.HoldsDrillOfTier(_content, bag));
        bag.SetSlot(3, new ItemStack("diamond_drill", 1));
        Assert.True(GearRules.HoldsDrillOfTier(_content, bag));
    }

    [Fact]
    public void AWeaponsDamagePerSecond_CountsItsPause()
    {
        float Dps(string item) => GearRules.DamagePerSecond(_content.GetItem(item)!.Tool);
        Assert.Equal(25f, Dps("gauss_pistol"), 3);
        Assert.Equal(12.5f, Dps("scrap_pistol"), 3);
        Assert.Equal(12.5f, GearRules.StarterDamagePerSecond(_content), 3);
        Assert.True(Dps("vibro_knife") > Dps("gauss_pistol"));
        Assert.Equal(0f, Dps("titanium_drill"));
    }

    // ---------------- The better-weapon tip ----------------

    [Fact]
    public void TheBetterWeaponTip_ComesAfterTheFirstFights_Once_AlsoInTheMiddleOfTheTraining()
    {
        var (server, transport) = World("weapon_once");
        var p = Fighter(server, SvGameServer.BetterWeaponAfterWins - 1);
        Assert.False(WeaponTipFits(server, p));

        p.State.AchievementCounters[AchievementCounters.Defeat] = SvGameServer.BetterWeaponAfterWins;
        Assert.True(WeaponTipFits(server, p));

        for (int i = 0; i < 40 && !transport.LineKeys(p).Contains(WeaponLine); i++)
        {
            server.SkipVegaTipCooldownsForTest(p.State.PlayerId);
            p.State.Position = new Vector3f(0.5f, 120f, 0.5f);
            server.TickForTest(1.0);
        }

        Assert.Equal(1, transport.LineKeys(p).Count(k => k == WeaponLine));
        Assert.False(WeaponTipFits(server, p));
    }

    [Fact]
    public void TheBetterWeaponTip_SaysBuild_WhenTheBlueprintIsKnownAlready()
    {
        const string buildLine = "vega.hint." + SvGameServer.BetterWeaponBuildLine;
        var (server, transport) = World("weapon_known");
        var p = Fighter(server);
        p.State.UnlockedBlueprints.Add("machete"); // no better than the starting pistol: never the one named
        p.State.UnlockedBlueprints.Add("vibro_knife");
        p.State.UnlockedBlueprints.Add("gauss_pistol");

        for (int i = 0; i < 40 && !transport.LineKeys(p).Contains(buildLine); i++)
        {
            server.SkipVegaTipCooldownsForTest(p.State.PlayerId);
            p.State.Position = new Vector3f(0.5f, 120f, 0.5f);
            server.TickForTest(1.0);
        }

        var line = Assert.Single(transport.To<ShipAiLine>(p), l => l.LineKey == buildLine);
        Assert.Equal(_content.CreateLocalizer(GameLocale.English).Get("item.gauss_pistol.name"), line.LineArg);
        Assert.DoesNotContain(WeaponLine, transport.LineKeys(p)); // not "research it"
        Assert.False(WeaponTipFits(server, p)); // one tip, told once
    }

    [Theory]
    [InlineData("gauss_pistol", false)]
    [InlineData("vibro_knife", false)]
    [InlineData("gauss_pistol", true)]
    public void TheBetterWeaponTip_StaysAway_WhenABetterWeaponIsOwned(string weapon, bool inTheHold)
    {
        var (server, _) = World("weapon_owned_" + weapon + inTheHold);
        var p = Fighter(server);
        Assert.True(WeaponTipFits(server, p));
        if (inTheHold)
        {
            p.Ships[p.ActiveShipId].Cargo.Add(weapon, 1, 1);
        }
        else
        {
            p.State.Inventory.SetSlot(8, new ItemStack(weapon, 1));
        }

        Assert.False(WeaponTipFits(server, p));
    }

    [Fact]
    public void TheBetterWeaponTip_NeverSpeaksIntoAFightOrACutscene()
    {
        var (server, _) = World("weapon_quiet");
        var p = Fighter(server);
        Assert.True(WeaponTipFits(server, p));

        // An enemy in sight.
        server.SpawnPlanetEnemyAtForTest(new Vector3f(12.5f, 120f, 0.5f), 0f);
        Assert.False(WeaponTipFits(server, p));
        p.State.Position = new Vector3f(300.5f, 120f, 0.5f);
        Assert.True(WeaponTipFits(server, p));

        // A blow a moment ago.
        double lastBlow = p.LastCombatAt;
        p.LastCombatAt = double.MaxValue;
        Assert.False(WeaponTipFits(server, p));
        p.LastCombatAt = lastBlow;
        Assert.True(WeaponTipFits(server, p));

        // A scene a moment ago.
        p.Story.CutsceneLastSentAt = server.VegaTipStateForTest(p.State.PlayerId, SvGameServer.BetterWeaponTip).Uptime;
        Assert.False(WeaponTipFits(server, p));
    }

    [Fact]
    public void TheBetterWeaponTip_IsSilent_WhereBuildingIsFree_AndBeforeAnythingWasCrafted()
    {
        var (creative, _) = World("weapon_free", c => c.Rules.GameMode = GameMode.Creative);
        Assert.False(WeaponTipFits(creative, Fighter(creative)));

        var (server, _) = World("weapon_no_craft");
        var p = Fighter(server);
        p.State.AchievementCounters.Remove(AchievementCounters.CraftAny);
        Assert.False(WeaponTipFits(server, p));
    }

    // ---------------- "You can unlock this now" ----------------

    [Fact]
    public void OfSeveralPossibleBlueprints_VegaNamesTheDrillFirst_ThenTheWeapon_ThenTheShip()
    {
        var (server, _) = World("order");
        var p = server.AddLocalPlayer("Marie");
        for (int i = 0; i < p.State.Inventory.SlotCount; i++)
        {
            p.State.Inventory.SetSlot(i, null);
        }

        p.State.KnowledgePoints = 23;
        p.State.Inventory.Add("data_fragment", 2, 99);
        p.State.Inventory.Add("iron_plate", 12, 99);
        p.State.Inventory.Add("cable", 8, 99);
        p.State.UnlockedBlueprints.Clear();

        Assert.Equal("titanium_drill", server.NextBlueprintTipForTest(p));
        p.State.UnlockedBlueprints.Add("titanium_drill");
        Assert.Equal("gauss_pistol", server.NextBlueprintTipForTest(p));
        p.State.UnlockedBlueprints.Add("gauss_pistol");

        int ship = 0;
        string? next;
        while ((next = server.NextBlueprintTipForTest(p)) is not null && _content.Blueprints[next].Category.StartsWith("Ship", StringComparison.Ordinal))
        {
            p.State.UnlockedBlueprints.Add(next);
            ship++;
        }

        Assert.True(ship > 0, "no blueprint for the ship was named before the rest");
        Assert.NotNull(next); // then the rest

        // Who owns such a drill and such a weapon already does not hear about them first.
        p.State.UnlockedBlueprints.Clear();
        p.State.Inventory.SetSlot(8, new ItemStack("diamond_drill", 1));
        p.State.Inventory.SetSlot(9, new ItemStack("plasma_sword", 1));
        Assert.StartsWith("Ship", _content.Blueprints[server.NextBlueprintTipForTest(p)!].Category);
    }

    // ---------------- The training's iron ----------------

    [Fact]
    public void TheTrainingsIronSteps_AddUp()
    {
        StoryStep Step(string id) => _content.Stories[Tutorial].Chapters.SelectMany(c => c.Steps).Single(s => s.Id == id);
        var smelt = _content.Recipes["iron_ingot"];
        var plate = _content.Recipes["iron_plate"];
        int crafts = Math.Max(1, Step("b4.1").Objective.Required);
        int ingots = crafts * smelt.Outputs[0].Count;

        Assert.True(Step("b3.2").Objective.Required >= crafts * smelt.Inputs[0].Count, "the ore of b3.2 is not enough for b4.1");
        Assert.True(ingots >= plate.Inputs[0].Count, "the ingots of b4.1 do not make the plate of b4.2");
        foreach (var lang in new[] { GameLocale.English, GameLocale.German })
        {
            Assert.Contains(ingots.ToString(), _content.CreateLocalizer(lang).Get("story.tutorial.b4.ingot.chip")); // the number the player reads
        }
    }

    [Fact]
    public void AnOldSave_ThatHadCraftedOnce_FinishesTheStepAtTheJoin()
    {
        var (server, transport) = World("old_half_step");
        PlayerSession Join(int conn)
        {
            server.HandlePayloadForTest(conn, NetCodec.Encode(new JoinRequest
            {
                ContentFingerprint = TestJoin.Fingerprint,
                PlayerName = "Ben",
                Features = new[] { ClientFeatures.Packs1 },
            }));
            return server.Sessions[conn];
        }

        var p = Join(1);
        p.State.StepProgress["tutorial:b4.1"] = 1; // "1 of 2" before the update
        server.DisconnectLocalPlayerForTest("Ben");
        transport.Sent.Clear();

        var back = Join(2);
        Assert.Contains(StoryPackKeys.StepDone(Tutorial, "b4.1"), back.State.Milestones);
        Assert.DoesNotContain("tutorial:b4.1", back.State.StepProgress.Keys);
        Assert.DoesNotContain("story.tutorial.b4.ingot.start", transport.LineKeys(back));
    }
}
