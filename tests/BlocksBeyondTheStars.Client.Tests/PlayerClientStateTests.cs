// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4320: the local player's state (<see cref="PlayerClientState"/>, moved out of GameBootstrap) — the pickup feed's
/// baseline and menu rule, the blueprint list, the research toast, the arcade badge, the achievement queues, and what a
/// player state update reports to the rig (cloak sound, boarding, observer line, zero-g, atmosphere, station snap).
/// </summary>
[Trait("Suite", "ClientCore")]
public sealed class PlayerClientStateTests
{
    private static readonly GameContent Content = TestContent.Shared;

    private static bool AllShown(BlueprintDefinition bp, System.Collections.Generic.ICollection<string> researched) => true;

    private static NetItemStack Stack(int slot, string item, int count) => new() { Slot = slot, Item = item, Count = count };

    private static InventoryUpdate Inventory(int knowledge = 0, params NetItemStack[] personal)
        => new() { Personal = personal, KnowledgePoints = knowledge, BlueprintsUnchanged = true };

    private static PlayerClientState Baselined(params NetItemStack[] personal)
    {
        var player = new PlayerClientState();
        player.OnInventory(Inventory(0, personal), menuOpen: false, Content, AllShown);
        return player;
    }

    [Fact]
    public void OwnState_BeforeTheJoinEveryUpdateCounts_AfterItOnlyOurs()
    {
        var player = new PlayerClientState();
        Assert.True(player.IsOwn(new PlayerStateUpdate { PlayerId = "someone" }));

        player.OnJoin("me");
        Assert.Equal("me", player.LocalPlayerId);
        Assert.True(player.IsOwn(new PlayerStateUpdate { PlayerId = "me" }));
        Assert.False(player.IsOwn(new PlayerStateUpdate { PlayerId = "someone" }));
    }

    [Fact]
    public void PickupFeed_TheFirstInventoryIsTheBaseline_NotAPickup()
    {
        var player = new PlayerClientState();
        player.OnInventory(Inventory(0, Stack(0, "stone", 40)), menuOpen: false, Content, AllShown);
        Assert.Empty(player.PickupGains);
        Assert.Equal(40, player.CountInSlot(0));
    }

    [Fact]
    public void PickupFeed_AGainAfterTheBaseline_IsQueued()
    {
        var player = Baselined(Stack(0, "stone", 40));
        player.OnInventory(Inventory(0, Stack(0, "stone", 45), Stack(1, "dirt", 2)), menuOpen: false, Content, AllShown);
        Assert.Equal(new[] { ("stone", 5), ("dirt", 2) }, player.PickupGains.ToArray());
    }

    [Fact]
    public void PickupFeed_AGainWhileAMenuIsOpen_IsDropped_AndNotReplayedLater()
    {
        var player = Baselined(Stack(0, "stone", 40));
        player.OnInventory(Inventory(0, Stack(0, "stone", 45)), menuOpen: true, Content, AllShown);
        Assert.Empty(player.PickupGains);

        player.OnInventory(Inventory(0, Stack(0, "stone", 45)), menuOpen: false, Content, AllShown);
        Assert.Empty(player.PickupGains); // the menu-time gain is the new baseline
    }

    [Fact]
    public void Join_MakesTheNextInventoryABaselineAgain_AndEmptiesTheQueues()
    {
        var player = Baselined(Stack(0, "stone", 40));
        player.OnInventory(Inventory(0, Stack(0, "stone", 45)), menuOpen: false, Content, AllShown);
        player.OnAchievementUnlocked(new AchievementUnlocked { Key = "a" });
        player.OnAchievementRewardDeferred(new AchievementRewardDeferred { Key = "b", SlotsNeeded = 1 });

        player.OnJoin("me");
        Assert.Empty(player.PickupGains);
        Assert.Empty(player.ResearchAvailable);
        Assert.Empty(player.AchievementsUnlocked);
        Assert.Empty(player.AchievementRewardsWaiting);

        player.OnInventory(Inventory(0, Stack(0, "stone", 99)), menuOpen: false, Content, AllShown);
        Assert.Empty(player.PickupGains);
    }

    [Fact]
    public void Blueprints_AnOmittedListMeansUnchanged_ASentListReplaces()
    {
        var player = new PlayerClientState();
        player.OnInventory(new InventoryUpdate { UnlockedBlueprints = new[] { "a", "b" } }, false, Content, AllShown);
        Assert.Equal(new[] { "a", "b" }, player.UnlockedBlueprints.OrderBy(k => k));

        player.OnInventory(new InventoryUpdate { BlueprintsUnchanged = true, UnlockedBlueprints = System.Array.Empty<string>() }, false, Content, AllShown);
        Assert.Equal(new[] { "a", "b" }, player.UnlockedBlueprints.OrderBy(k => k));

        player.OnInventory(new InventoryUpdate { UnlockedBlueprints = new[] { "c" } }, false, Content, AllShown);
        Assert.Equal(new[] { "c" }, player.UnlockedBlueprints);
    }

    [Fact]
    public void Inventory_SlotCountZeroKeepsTheLastOne_AMissingEquipmentListIsEmpty()
    {
        var player = new PlayerClientState();
        Assert.Equal(24, player.PersonalSlots); // a server from before the slots
        player.OnInventory(new InventoryUpdate { PersonalSlotCount = 36, CargoSlotCount = 12 }, false, Content, AllShown);
        Assert.Equal(36, player.PersonalSlots);
        Assert.Equal(12, player.CargoSlots);

        player.OnInventory(new InventoryUpdate { PersonalSlotCount = 0, Equipment = null! }, false, Content, AllShown);
        Assert.Equal(36, player.PersonalSlots);
        Assert.Empty(player.Equipment);
        Assert.Equal(0, player.CargoSlots);
    }

    /// <summary>#4870: the server sends the hold only aboard. The path counts what the client saw there last, on foot and on the
    /// next world too; what can be crafted follows the live list.</summary>
    [Fact]
    public void PathHold_RemembersTheHoldOnFoot_UntilAnotherShipOrANewJoin()
    {
        var player = new PlayerClientState();
        void Aboard(string item) => player.OnInventory(new InventoryUpdate { Cargo = new[] { Stack(0, item, 10) }, CargoSlotCount = 48 }, false, Content, AllShown);
        void OnFoot() => player.OnInventory(new InventoryUpdate(), false, Content, AllShown);
        void Ships(string active) => player.Hold.OnShips(new[] { new NetOwnedShip { Id = "a", Active = active == "a" }, new NetOwnedShip { Id = "b", Active = active == "b" } });

        player.OnJoin("me");
        Aboard("titanium_plate"); // the join sends the inventory before the ships
        Ships("a");
        OnFoot();
        Assert.Empty(player.Cargo);
        Assert.Equal("titanium_plate", Assert.Single(player.Hold.Stacks).Item);

        Ships("a"); // a module was fitted: the same ship
        Assert.Single(player.Hold.Stacks);
        player.OnInventory(new InventoryUpdate { CargoSlotCount = 48 }, false, Content, AllShown); // aboard, and the hold is empty
        Assert.Empty(player.Hold.Stacks);

        // Switched while landed: the snap and the new ship's hold come before the ship list.
        Aboard("titanium_plate");
        player.OnRespawnNotice(new RespawnNotice { Reason = PathHold.SwitchedToken });
        Aboard("cable");
        Ships("b");
        OnFoot();
        Assert.Equal("cable", Assert.Single(player.Hold.Stacks).Item);

        Ships("a"); // switched without stepping aboard: nobody told what is in there
        Assert.Empty(player.Hold.Stacks);

        // Outside, the path's message says what lies in the ship, also what came in meanwhile.
        void Told(params NetItemStack[] hold) => player.Hold.OnPath(new GuidedPathState { HoldTold = true, Hold = hold });
        Aboard("cable");
        OnFoot();
        Told(Stack(0, "cable", 10), Stack(1, "iron_plate", 40));
        Assert.Equal(2, player.Hold.Stacks.Length);
        Ships("b"); // switched outside: the next message says what the other ship holds, unless it holds the same
        Assert.Equal(2, player.Hold.Stacks.Length);
        Told();
        Assert.Empty(player.Hold.Stacks);
        Aboard("titanium_plate"); // aboard the live list counts at once
        Assert.Equal("titanium_plate", Assert.Single(player.Hold.Stacks).Item);
        Told(Stack(0, "cable", 10));
        player.Hold.OnPath(new GuidedPathState());
        Assert.Equal("titanium_plate", Assert.Single(player.Hold.Stacks).Item);

        Told(Stack(0, "cable", 10));
        player.OnJoin("me");
        Assert.Empty(player.Hold.Stacks);
    }

    [Fact]
    public void ResearchToast_NewlyCrossedThresholds_CheapestFirst_AtMostSix()
    {
        var player = Baselined();
        int top = Content.Blueprints.Values.Max(b => b.KnowledgeCost);
        player.OnInventory(Inventory(top), menuOpen: false, Content, AllShown);

        var queued = player.ResearchAvailable.Select(k => Content.Blueprints[k].KnowledgeCost).ToArray();
        Assert.Equal(PlayerClientState.ResearchToastCap, queued.Length);
        Assert.Equal(queued.OrderBy(c => c), queued);
        Assert.All(queued, c => Assert.True(c > 0 && c <= top));
        Assert.Equal(top, player.Knowledge);

        // The queue is full: a further gain announces nothing more.
        player.OnInventory(Inventory(top + 1), menuOpen: false, Content, AllShown);
        Assert.Equal(PlayerClientState.ResearchToastCap, player.ResearchAvailable.Count);
    }

    [Fact]
    public void ResearchToast_OnlyThresholdsAboveTheOldTotal_AndNeverOnTheBaseline()
    {
        var costs = Content.Blueprints.Values.Select(b => b.KnowledgeCost).Where(c => c > 0).Distinct().OrderBy(c => c).ToArray();
        int low = costs[2], high = costs[3];

        var player = new PlayerClientState();
        player.OnInventory(Inventory(low), menuOpen: false, Content, AllShown); // the join's snapshot
        Assert.Empty(player.ResearchAvailable);

        player.OnInventory(Inventory(high), menuOpen: false, Content, AllShown);
        Assert.NotEmpty(player.ResearchAvailable);
        Assert.All(player.ResearchAvailable, k => Assert.Equal(high, Content.Blueprints[k].KnowledgeCost));
    }

    [Fact]
    public void ResearchToast_SkipsUnlockedAndHiddenBlueprints()
    {
        var cheapest = Content.Blueprints.Values.Where(b => b.KnowledgeCost > 0).OrderBy(b => b.KnowledgeCost).Take(2).ToArray();
        var player = new PlayerClientState();
        player.OnInventory(new InventoryUpdate { UnlockedBlueprints = new[] { cheapest[0].Key } }, false, Content, AllShown);

        player.OnInventory(new InventoryUpdate { BlueprintsUnchanged = true, KnowledgePoints = cheapest[1].KnowledgeCost }, false, Content,
            (bp, _) => bp.Key != cheapest[1].Key);
        Assert.DoesNotContain(cheapest[0].Key, player.ResearchAvailable);
        Assert.DoesNotContain(cheapest[1].Key, player.ResearchAvailable);
    }

    [Fact]
    public void ResearchToast_NeedsContent()
    {
        var player = new PlayerClientState();
        player.OnInventory(Inventory(0), false, null, AllShown);
        player.OnInventory(Inventory(10_000), false, null, AllShown);
        Assert.Empty(player.ResearchAvailable);
        Assert.Equal(10_000, player.Knowledge);
    }

    [Fact]
    public void Arcade_TheFirstListSeeds_OnlyALaterGrowthBadges()
    {
        var player = new PlayerClientState();
        Assert.False(player.OnGameUnlocks(new GameUnlocks { Unlocked = new[] { "pong", "snake" } }));
        Assert.False(player.NewArcadeUnseen);

        Assert.False(player.OnGameUnlocks(new GameUnlocks { Unlocked = new[] { "pong", "tetris" } })); // same size: no pickup
        Assert.False(player.NewArcadeUnseen);
        Assert.Equal(new[] { "pong", "tetris" }, player.UnlockedGames.OrderBy(k => k));

        Assert.True(player.OnGameUnlocks(new GameUnlocks { Unlocked = new[] { "pong", "tetris", "snake" } }));
        Assert.True(player.NewArcadeUnseen);
        player.MarkArcadeSeen();
        Assert.False(player.NewArcadeUnseen);
    }

    [Fact]
    public void Achievements_AMissingListReadsEmpty()
    {
        var player = new PlayerClientState();
        player.OnAchievements(new AchievementList { Items = { new NetAchievement { Key = "miner" } }, Counters = { ["mined"] = 3 } });
        Assert.Single(player.Achievements);
        Assert.Equal(3, player.AchievementCounters["mined"]);

        player.OnAchievements(null);
        Assert.Empty(player.Achievements);
        Assert.Empty(player.AchievementCounters);
    }

    [Fact]
    public void AchievementBanners_AtMostSixWait_AndAKeylessUnlockIsIgnored()
    {
        var player = new PlayerClientState();
        player.OnAchievementUnlocked(null);
        player.OnAchievementUnlocked(new AchievementUnlocked { Key = string.Empty });
        Assert.Empty(player.AchievementsUnlocked);

        for (int i = 0; i < 9; i++)
        {
            player.OnAchievementUnlocked(new AchievementUnlocked { Key = "a" + i });
        }

        Assert.Equal(new[] { "a0", "a1", "a2", "a3", "a4", "a5" }, player.AchievementsUnlocked.ToArray());
    }

    [Fact]
    public void RewardsWaiting_AtMostSix_StillSaidBeyondTheCap_NotForAKeylessOne()
    {
        var player = new PlayerClientState();
        Assert.False(player.OnAchievementRewardDeferred(null));
        Assert.False(player.OnAchievementRewardDeferred(new AchievementRewardDeferred { Key = string.Empty }));

        for (int i = 0; i < 8; i++)
        {
            Assert.True(player.OnAchievementRewardDeferred(new AchievementRewardDeferred { Key = "r" + i, SlotsNeeded = i }));
        }

        Assert.Equal(PlayerClientState.AchievementBannerQueueCap, player.AchievementRewardsWaiting.Count);
        Assert.Equal(("r0", 0), player.AchievementRewardsWaiting.Peek());
    }

    [Fact]
    public void BioLab_EveryAnswerCounts()
    {
        var player = new PlayerClientState();
        var answer = new BioLabResult { Success = true };
        player.OnBioLabResult(answer);
        player.OnBioLabResult(answer);
        Assert.Same(answer, player.LastBioLabResult);
        Assert.Equal(2, player.BioLabResultCount);
    }

    [Fact]
    public void State_TakesTheVitals()
    {
        var player = new PlayerClientState();
        player.OnPlayerState(new PlayerStateUpdate
        {
            Health = 40,
            Oxygen = 30,
            SuitEnergy = 20,
            Hunger = 10,
            SuitClimateActive = true,
            Exposure = 0.5f,
            ExposureActive = true,
            ExposureHot = true,
            Uneasy = true,
            LifeSupportSource = 2,
            InEva = true,
            CanFly = true,
            AiCoreTier = 3,
        });
        Assert.Equal((40f, 30f, 20f, 10f), (player.Health, player.Oxygen, player.SuitEnergy, player.Hunger));
        Assert.True(player.SuitClimateActive && player.ExposureActive && player.ExposureHot && player.Uneasy && player.InEva && player.CanFly);
        Assert.Equal(0.5f, player.Exposure);
        Assert.Equal(2, player.LifeSupportSource);
        Assert.Equal(3, player.AiCoreTier);
    }

    [Fact]
    public void Cloak_ItsSoundPlaysOnAFlip_NotForTheObserver()
    {
        var player = new PlayerClientState();
        Assert.True(player.OnPlayerState(new PlayerStateUpdate { Stealthed = true }).HasFlag(PlayerStateChanges.CloakCue));
        Assert.True(player.Stealthed);
        Assert.False(player.OnPlayerState(new PlayerStateUpdate { Stealthed = true }).HasFlag(PlayerStateChanges.CloakCue)); // no flip

        // The fleet admin's observer mode cloaks with the same flag: silent on the way in and on the way out.
        Assert.False(player.OnPlayerState(new PlayerStateUpdate { Stealthed = false, Spectating = true }).HasFlag(PlayerStateChanges.CloakCue));
        Assert.False(player.OnPlayerState(new PlayerStateUpdate { Stealthed = true, Spectating = false }).HasFlag(PlayerStateChanges.CloakCue));
        Assert.True(player.Stealthed);
    }

    [Fact]
    public void Boarding_ReportsOnlyTheNotAboardToAboardEdge()
    {
        var player = new PlayerClientState();
        Assert.True(player.OnPlayerState(new PlayerStateUpdate { AboardShip = true }).HasFlag(PlayerStateChanges.Boarded));
        Assert.True(player.Aboard);
        Assert.False(player.OnPlayerState(new PlayerStateUpdate { AboardShip = true }).HasFlag(PlayerStateChanges.Boarded));
        player.OnPlayerState(new PlayerStateUpdate { AboardShip = false });
        Assert.True(player.OnPlayerState(new PlayerStateUpdate { AboardShip = true }).HasFlag(PlayerStateChanges.Boarded));
    }

    [Fact]
    public void Observer_TheLineShowsOnEachFlip_NotForAFallenPlayer()
    {
        var player = new PlayerClientState();
        Assert.True(player.OnPlayerState(new PlayerStateUpdate { Spectating = true }).HasFlag(PlayerStateChanges.AnnounceSpectating));
        Assert.False(player.OnPlayerState(new PlayerStateUpdate { Spectating = true }).HasFlag(PlayerStateChanges.AnnounceSpectating));
        Assert.True(player.OnPlayerState(new PlayerStateUpdate { Spectating = false }).HasFlag(PlayerStateChanges.AnnounceSpectating));

        player.OnRespawnOptions(new RespawnOptions { Fallen = true });
        Assert.True(player.WatchingFallen);
        Assert.False(player.OnPlayerState(new PlayerStateUpdate { Spectating = true }).HasFlag(PlayerStateChanges.AnnounceSpectating));
        Assert.True(player.Spectating);
        Assert.False(player.OnPlayerState(new PlayerStateUpdate { Spectating = false }).HasFlag(PlayerStateChanges.AnnounceSpectating));
        Assert.False(player.WatchingFallen); // the watching is over
    }

    [Fact]
    public void RespawnOptions_WithoutAFall_LeaveTheWatchingAlone()
    {
        var player = new PlayerClientState();
        player.OnRespawnOptions(new RespawnOptions { Fallen = false });
        Assert.False(player.WatchingFallen);
    }

    [Fact]
    public void ZeroG_AFlipReports_AndSilencesTheAtmosphereLine()
    {
        var player = new PlayerClientState();
        var changes = player.OnPlayerState(new PlayerStateUpdate { StationZeroG = true, AboveAtmosphere = true });
        Assert.True(changes.HasFlag(PlayerStateChanges.ZeroGChanged));
        Assert.False(changes.HasFlag(PlayerStateChanges.AnnounceAtmosphere));
        Assert.True(player.StationZeroG && player.OnFootInSpace);
        Assert.False(player.OnPlayerState(new PlayerStateUpdate { StationZeroG = true, AboveAtmosphere = true }).HasFlag(PlayerStateChanges.ZeroGChanged));
    }

    [Fact]
    public void Atmosphere_TheLineShowsOnAPlanetOnly()
    {
        var player = new PlayerClientState();
        Assert.True(player.OnPlayerState(new PlayerStateUpdate { AboveAtmosphere = true }).HasFlag(PlayerStateChanges.AnnounceAtmosphere));
        Assert.True(player.OnPlayerState(new PlayerStateUpdate { AboveAtmosphere = false }).HasFlag(PlayerStateChanges.AnnounceAtmosphere));
        Assert.False(player.OnFootInSpace);

        // A station's float has its own server line.
        var changes = player.OnPlayerState(new PlayerStateUpdate { AboveAtmosphere = true, StationName = "Hub" });
        Assert.False(changes.HasFlag(PlayerStateChanges.AnnounceAtmosphere));
        Assert.True(player.OnFootInSpace);
    }

    [Fact]
    public void Station_AChangeSnapsTheBody_LeavingClearsTheRenameTarget()
    {
        var player = new PlayerClientState();
        Assert.False(player.OnPlayerState(new PlayerStateUpdate { StationName = string.Empty }).HasFlag(PlayerStateChanges.StationChanged));

        Assert.True(player.OnPlayerState(new PlayerStateUpdate { StationName = "Hub" }).HasFlag(PlayerStateChanges.StationChanged));
        player.OnStationBoarded("st-1");
        Assert.Equal("st-1", player.CurrentStationId);
        Assert.False(player.OnPlayerState(new PlayerStateUpdate { StationName = "Hub" }).HasFlag(PlayerStateChanges.StationChanged));
        Assert.Equal("st-1", player.CurrentStationId); // still aboard

        Assert.True(player.OnPlayerState(new PlayerStateUpdate { StationName = string.Empty }).HasFlag(PlayerStateChanges.StationChanged));
        Assert.Equal(string.Empty, player.CurrentStationId);

        player.OnStationBoarded(null);
        Assert.Equal(string.Empty, player.CurrentStationId);
    }

    [Fact]
    public void ReturnToShip_ARobberWaitsOnNegativeFightSeconds_ArrivalsAndRefusalsCount()
    {
        var player = new PlayerClientState();
        player.OnPlayerState(new PlayerStateUpdate { ReturnToShipFightSeconds = -1f });
        Assert.True(player.ReturnToShipRobberWaiting);
        player.OnPlayerState(new PlayerStateUpdate { ReturnToShipFightSeconds = 5f });
        Assert.False(player.ReturnToShipRobberWaiting);

        player.OnRespawnNotice(new RespawnNotice { Reason = "@srv.died" });
        Assert.Equal(0, player.ReturnToShipArrivals);
        player.OnRespawnNotice(new RespawnNotice { Reason = ReturnToShipRules.DoneToken });
        Assert.Equal(1, player.ReturnToShipArrivals);

        player.OnReturnToShipRefused("In a fight");
        player.OnReturnToShipRefused("Not landed");
        Assert.Equal(2, player.ReturnToShipRefusals);
        Assert.Equal("Not landed", player.ReturnToShipRefusalText);
    }

    [Fact]
    public void SuitStats_WithoutContentTheBase_WithTheWornTankItsBonus()
    {
        var player = new PlayerClientState();
        player.OnInventory(new InventoryUpdate { Equipment = new[] { Stack(3, "oxygen_tank_2", 1) } }, false, null, AllShown);
        Assert.Equal(100f, player.SuitOxygenMax);
        Assert.True(player.Wears("oxygen_tank_2"));
        Assert.Equal("oxygen_tank_2", player.ItemInEquipSlot(3));
        Assert.Equal(string.Empty, player.ItemInEquipSlot(4));

        player.OnInventory(new InventoryUpdate { Equipment = new[] { Stack(3, "oxygen_tank_2", 1) } }, false, Content, AllShown);
        Assert.Equal(200f, player.SuitOxygenMax);
        Assert.Equal(new[] { "oxygen_tank_2" }, player.WornKeys());
        Assert.False(player.WearsLamp(Content));
    }

    [Fact]
    public void Slots_AnEmptySlotReadsEmpty()
    {
        var player = Baselined(Stack(2, "stone", 7));
        Assert.Equal("stone", player.ItemInSlot(2));
        Assert.Equal(string.Empty, player.ItemInSlot(1));
        Assert.Equal(0, player.CountInSlot(1));
    }
}
