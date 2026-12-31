// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Missions;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.Story;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>#4864: what VEGA says a player can make, and what an ore is for — in every world mode: first what a step or a mission
/// needs, then better gear, then the short list of useful things; else nothing. The guided path has its own tests
/// (<see cref="GuidedHintsTests"/>).</summary>
public sealed class CraftHintsTests : IDisposable
{
    private const string T = SvGameServer.OfficialTutorialPackId;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_craft_hints_" + Guid.NewGuid().ToString("N"));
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

    /// <summary>A world without a story, and a player on foot with empty hands who knows no blueprint.</summary>
    private (SvGameServer Server, PlayerSession Player) World()
    {
        var config = new ServerConfig
        {
            WorldName = "w",
            Seed = 4242,
            StartPlanet = "rocky",
            AutoSaveIntervalMinutes = 9999,
            ViewDistanceChunks = 1,
            PlaceStarterShip = false,
            PlaceSettlements = false,
            PlaceWrecks = false,
            PlaceFactories = false,
        };
        config.Rules.StoryId = StoryRegistry.NoneStoryId;
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "w"));
        _repos.Add(repo);
        var server = new SvGameServer(config, _content, new RecordingTransport(), repo);
        server.Start();
        Assert.NotEmpty(server.PlayerPacks); // compiled when a client joins; a local player does not ask for them
        var p = server.AddLocalPlayer("Marie");
        for (int i = 0; i < p.State.Inventory.SlotCount; i++)
        {
            p.State.Inventory.SetSlot(i, null);
        }

        p.State.UnlockedBlueprints.Clear();
        p.State.StepProgress.Clear();
        p.State.Milestones.Add(StoryPackKeys.Started(T));
        p.State.AboardShip = false;
        p.State.Position = new Vector3f(0.5f, 120f, 0.5f);
        return (server, p);
    }

    private static void Give(PlayerSession p, string item, int count) => p.State.Inventory.Add(item, count, 999);

    private void GiveFor(PlayerSession p, string recipe)
    {
        foreach (var input in _content.GetRecipe(recipe)!.Inputs)
        {
            Give(p, input.Item, input.Count);
        }
    }

    private static void Accept(PlayerSession p, string mission)
        => p.State.Missions.Add(new MissionProgress { MissionId = mission, Status = MissionStatus.Active, ObjectiveProgress = new List<int> { 0 } });

    private string Name(string item) => _content.CreateLocalizer(Shared.Localization.GameLocale.English).Get(_content.GetItem(item)!.NameKey);

    // ---------------- "You can make this now" ----------------

    /// <summary>The report behind it: her three tellings went to ingots, plates and wire.</summary>
    [Fact]
    public void WithNothingUsefulInReach_VegaIsSilent()
    {
        var (server, p) = World();
        Give(p, "iron_ore", 99);
        Give(p, "iron_ingot", 99);
        Give(p, "copper_ore", 99);
        Assert.Null(server.CraftTipForTest(p));

        GiveFor(p, "medpack");
        Assert.Equal(("medpack", string.Empty), server.CraftTipForTest(p));
    }

    [Fact]
    public void TheOrder_IsStepOrMission_ThenBetterGear_ThenTheList()
    {
        var (server, p) = World();
        GiveFor(p, "medpack");
        GiveFor(p, "campfire");
        Assert.Equal("campfire", server.CraftTipForTest(p)!.Value.Key); // the list's own order

        GiveFor(p, "titanium_drill");
        Assert.Equal("campfire", server.CraftTipForTest(p)!.Value.Key); // the plan is missing
        p.State.UnlockedBlueprints.Add("titanium_drill");
        Assert.Equal("titanium_drill", server.CraftTipForTest(p)!.Value.Key);

        Accept(p, "supply_cables");
        p.State.Inventory.Remove("cable", 99);
        Give(p, "copper_ore", 1);
        var part = server.CraftTipForTest(p)!.Value;
        Assert.Equal("copper_wire", part.Key); // a part of what the mission still misses
        Assert.NotEmpty(part.For);

        p.State.StepProgress[T + ":b4.2"] = 0; // the lesson asks for an iron plate
        Give(p, "iron_ingot", 2);
        Assert.Equal(("iron_plate", string.Empty), server.CraftTipForTest(p));
    }

    [Fact]
    public void APart_IsNamedOnlyWhileItIsShort()
    {
        var (server, p) = World();
        p.State.StepProgress[T + ":b4.2"] = 0;
        Give(p, "iron_ore", 3);
        Assert.Equal(("iron_ingot", Name("iron_plate")), server.CraftTipForTest(p));

        p.Ships[p.ActiveShipId].Cargo.Add("iron_ingot", 4, 99); // enough of them in the hold
        Assert.Null(server.CraftTipForTest(p));
    }

    [Theory]
    [InlineData("backpack")]
    [InlineData("hold")]
    [InlineData("worn")]
    public void GearThePlayerHas_IsNotNamedAgain(string where)
    {
        var (server, p) = World();
        p.State.UnlockedBlueprints.Add("helmet");
        GiveFor(p, "helmet");
        Assert.Equal("helmet", server.CraftTipForTest(p)!.Value.Key);

        var into = where switch { "hold" => p.Ships[p.ActiveShipId].Cargo, "worn" => p.State.Equipment, _ => p.State.Inventory };
        into.SetSlot(into.SlotCount - 1, new ItemStack("helmet", 1));
        Assert.Null(server.CraftTipForTest(p));
    }

    /// <summary>A block leaves the backpack when it is put up: it is not "missing" then.</summary>
    [Fact]
    public void AForge_IsNamedOnce_AndNotWhereTheShipHasARefinery()
    {
        var (server, p) = World();
        GiveFor(p, "forge");
        Assert.Equal("forge", server.CraftTipForTest(p)!.Value.Key);

        p.Ships[p.ActiveShipId].Modules.Add("refinery");
        Assert.NotEqual("forge", server.CraftTipForTest(p)?.Key);
        p.Ships[p.ActiveShipId].Modules.Remove("refinery");
        p.State.AchievementCounters[AchievementCounters.Craft("forge")] = 1;
        Assert.NotEqual("forge", server.CraftTipForTest(p)?.Key);
    }

    /// <summary>The better thing is made from the simple one: whoever has it does not need the simple one again.</summary>
    [Theory]
    [InlineData("hand_scanner", "advanced_scanner")]
    [InlineData("comm_radio", "system_radio")]
    [InlineData("comm_radio", "galaxy_radio")]
    [InlineData("climbing_gloves", "climbing_claws")]
    public void AThingThatWasMadeIntoABetterOne_IsNotNamedAgain(string simple, string better)
    {
        var (server, p) = World();
        p.State.UnlockedBlueprints.Add(simple);
        GiveFor(p, simple);
        Assert.Equal(simple, server.CraftTipForTest(p)!.Value.Key);
        p.State.Equipment.SetSlot(0, new ItemStack(better, 1));
        Assert.NotEqual(simple, server.CraftTipForTest(p)?.Key);
    }

    [Fact]
    public void ALabInTheShip_IsALab()
    {
        var (server, p) = World();
        p.State.UnlockedBlueprints.Add("bio_lab");
        GiveFor(p, "bio_lab");
        p.State.AchievementCounters[AchievementCounters.Craft("workbench")] = 1;
        p.State.AchievementCounters[AchievementCounters.Craft("forge")] = 1;
        p.State.AchievementCounters[AchievementCounters.Craft("crate")] = 1;
        Assert.Equal("bio_lab", server.CraftTipForTest(p)?.Key);
        p.Ships[p.ActiveShipId].Modules.Add("bio_lab");
        Assert.NotEqual("bio_lab", server.CraftTipForTest(p)?.Key);
    }

    /// <summary>A story the player put away keeps its counters, so that they can come back to it. Until then it wants nothing.</summary>
    [Fact]
    public void AStepOfAStoryThatIsSwitchedOff_IsNoReason()
    {
        var (server, p) = World();
        p.State.StepProgress[T + ":b4.2"] = 0;
        Give(p, "iron_ingot", 2);
        Assert.Equal("iron_plate", server.CraftTipForTest(p)!.Value.Key);
        p.State.Inventory.Remove("iron_ingot", 2);
        Assert.Equal(Name("iron_plate"), server.NeededForForTest(p, "iron_ore"));

        p.State.Milestones.Add(StoryPackKeys.OptOut(T));
        Assert.Equal(Name("forge"), server.NeededForForTest(p, "iron_ore"));
        Give(p, "iron_ingot", 2);
        Assert.Null(server.CraftTipForTest(p));

        p.State.Milestones.Remove(StoryPackKeys.OptOut(T));
        Assert.Equal("iron_plate", server.CraftTipForTest(p)!.Value.Key);
    }

    /// <summary>The list in the data names only things a player can really make, and nothing is a hint that is bought.</summary>
    [Fact]
    public void EveryListedThing_HasARecipeOfItsOwn_AndNothingIsBought()
    {
        var hints = new CraftHintIndex(_content).All;
        Assert.NotEmpty(_content.CategoryCatalog!.CraftTips);
        Assert.Equal(_content.CategoryCatalog.CraftTips.Count, _content.CategoryCatalog.CraftTips.Distinct().Count());
        Assert.All(_content.CategoryCatalog.CraftTips, tip => Assert.Contains(hints, h => h.Item.Key == tip));
        Assert.All(hints, h => Assert.False(h.Recipe.Station is CraftingStation.Market or CraftingStation.Factory or CraftingStation.Transmuter, h.Recipe.Key));
        Assert.True(hints.Count < _content.Recipes.Count / 3, $"{hints.Count} hints: the search is meant to be short");
    }

    /// <summary>Used up, waiting or switched off: the search does not run at all.</summary>
    [Fact]
    public void NoSearch_ForATipThatMayNotSpeak()
    {
        var (server, p) = World();
        server.SkipTutorialForTest(p);
        Assert.True(server.OpportunityTipsOpenForTest(p));
        GiveFor(p, "medpack");
        bool Looks()
        {
            p.Vega.VegaTipReadyAt = 0.0;
            return server.VegaTipCandidatesForTest(p.State.PlayerId).Candidates.Contains("craftable_now");
        }

        Assert.True(Looks());
        p.Vega.VegaTipCooldownUntil["craftable_now"] = double.MaxValue;
        Assert.False(Looks());
        p.Vega.VegaTipCooldownUntil.Clear();
        p.Vega.VegaHintsMuted = true;
        Assert.False(Looks());
        p.Vega.VegaHintsMuted = false;
        p.State.Milestones.UnionWith(new[] { "vega:hint:craftable_now", "vega:hint:craftable_now#2" });
        Assert.True(Looks());
        p.State.Milestones.Add("vega:hint:craftable_now#3");
        Assert.False(Looks());
        Assert.NotNull(server.CraftTipForTest(p)); // there would still be something to say
    }

    // ---------------- "This ore is what you are short of" ----------------

    [Fact]
    public void AnOre_IsNamedForWhatThePlayerWants_InTheSameOrder()
    {
        var (server, p) = World();
        Assert.Equal(Name("forge"), server.NeededForForTest(p, "iron_ore")); // the first useful thing made of it, not the ingot

        p.State.UnlockedBlueprints.Add("gauss_pistol");
        Assert.Equal(Name("gauss_pistol"), server.NeededForForTest(p, "iron_ore"));

        p.State.StepProgress[T + ":b4.2"] = 0;
        Assert.Equal(Name("iron_plate"), server.NeededForForTest(p, "iron_ore"));
        Give(p, "iron_ingot", 2); // enough for the plate: back to the pistol
        Assert.Equal(Name("gauss_pistol"), server.NeededForForTest(p, "iron_ore"));
    }

    [Fact]
    public void AnOreForNothingOnTheList_IsNotNeeded()
    {
        var (server, p) = World();
        var hints = new CraftHintIndex(_content);
        string useless = _content.Blocks.Keys.First(b => b.EndsWith("_ore", StringComparison.Ordinal) && hints.Using(b).Count == 0
            && _content.Recipes.Values.Any(r => r.Inputs.Any(i => i.Item == b)));
        Assert.Null(server.NeededForForTest(p, useless));
    }
}
