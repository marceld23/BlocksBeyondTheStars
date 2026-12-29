// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.Geometry;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>What a pilot who flies over a planet may send (#4790). Every intent the server handles is in one of three lists: it goes
/// through, it is refused with "Land first.", or it is refused without a word. A new intent belongs in one of them, by decision.</summary>
public sealed class AirborneGateTests : IDisposable
{
    /// <summary>Sent as a client sends them with nothing filled in (the switches: "off").</summary>
    private const string GoesThrough =
        "AdminCommandIntent AdminJumpIntent AdminModeIntent AdminPanelIntent AdminReportAction " +
        "AllianceResponseIntent BumpReport CallAdminIntent ChatIntent ClimbToOrbitIntent CoreDialogueChoiceIntent " +
        "CrewActionIntent CutsceneSeenIntent DirectChatIntent DissolveAllianceIntent DockResponseIntent " +
        "FarTerrainTileRequest FlightPoseIntent HyperjumpSystemIntent LandHereIntent MarkerActionIntent " +
        "MinigameResultIntent MoveIntent NoteActionIntent OpenCalendarDoorIntent PadApproachIntent PauseIntent " +
        "PlayerReportIntent PlaytestWatchIntent PublishWorldTextureIntent ReleaseRopeIntent " +
        "RemoveWorldTextureIntent RequestAllianceIntent RequestAllianceListIntent RequestBaseResidentsIntent " +
        "RequestCompanionsIntent RequestKnownNpcsIntent RequestLandingPadsIntent RequestMissions RequestStarMap " +
        "RequestStoryResolutionIntent SaveGameIntent SelectHotbarIntent SetAppearanceIntent SetBasePadIntent " +
        "SetBodyPaintIntent SetFaceIntent SetFestivalPrefsIntent SetGlidingIntent SetJetpackIntent SetLampIntent " +
        "SetNpcCallsIntent SetPlaceNameIntent SetSeatedIntent SetToolLookIntent SetWorldRulesIntent " +
        "SkipOnboardingIntent StoryMinigameResultIntent StoryPackIntent StorySelectIntent TradeCancelIntent " +
        "TradeRespondIntent TransitLaunchDoneIntent TravelIntent UiTutorialEvent UnlockGameIntent VoiceFrame";

    private const string LandFirst =
        "AcceptMissionIntent AttackEntityIntent BanditResponseIntent BeamTeleportIntent BioLabIntent " +
        "BoardStationIntent BuildShipModuleIntent BuildVehicleDesignIntent CarryBlockIntent ClaimStructureIntent " +
        "ClaimWreckIntent ConsumeItemIntent ContributeRelayIntent CopyBuildIntent CoreHackIntent CraftIntent " +
        "CraftShipIntent CreateMissionIntent CreativeTakeItemIntent CustomShapeCraftIntent " +
        "DeployStationCoreIntent DepositContainerIntent DisassembleIntent DiscardItemIntent DiscardSampleIntent " +
        "DockRequestIntent DoorInteractIntent DuelIntent EditPinboardIntent EditSignIntent EnterSpeederIntent " +
        "EnterTrainIntent EquipItemIntent ExitSpeederIntent ExitTrainIntent FeedCompanionIntent " +
        "GiveCompanionGearIntent GiveSampleToStationIntent InterviewAnswerIntent LeaveStationIntent " +
        "LightSwitchIntent LinkDoorKeyIntent LoadRationIntent LootContainerIntent MarketTradeIntent " +
        "MineBlockIntent MoveBagItemIntent MoveCargoItemIntent MoveContainerItemIntent MoveItemIntent " +
        "NpcDialogChoiceIntent OpenBagIntent OpenContainerIntent PaintBlockIntent PaintCraftIntent " +
        "PasteBuildIntent PlaceBlockIntent PlacePosterIntent PlanetScanIntent PlayerEmoteIntent " +
        "RecallVehicleIntent RefuelSpeederIntent ReleaseCompanionIntent RemovePosterIntent RepairShipIntent " +
        "RepairWreckIntent ReturnToShipIntent ScanEntityIntent ScanIntent SetBaseNameIntent SetBeaconLabelIntent " +
        "SetBeamNameIntent SetCompanionFollowIntent SetCompanionNameIntent SetContainerFilterIntent " +
        "SetCrystalDeviceIntent SetSpawnPointIntent SetStationNameIntent SetStationZeroGIntent SetTrainIntent " +
        "ShapeCraftIntent ShootBlockIntent StowSpeederIntent StowTrainIntent StructureEditIntent SwitchShipIntent " +
        "TakeCompanionGearIntent TalkToCompanionIntent TalkToNpcIntent TameRespondIntent TeleportToPlayerIntent " +
        "TeleportToPointIntent TeleportToShipIntent ThrowBlockIntent ThrowFoodIntent TintCraftIntent " +
        "ToggleStealthIntent TradeConfirmIntent TradeCreditsIntent TradeKnowledgeIntent TradeOfferIntent " +
        "TradeRequestIntent TurnInMissionIntent UndockIntent UnequipItemIntent UninstallShipModuleIntent " +
        "UnlockBlueprintIntent UseBlockIntent UseGadgetIntent VehicleFireIntent VisitShipIntent " +
        "WormholeTransitIntent YieldIntent";

    /// <summary>What a client sends by itself or late.</summary>
    private const string Quiet =
        "AtmosphereApproachIntent BeamWeaponIntent CancelEntryIntent EnterAtmosphereIntent EnterShipIntent " +
        "EnterSpaceIntent EntryCoverClosedIntent ExitShipIntent FallDamageIntent FireWeaponIntent FxIntent " +
        "LeaveSpaceIntent LiftOffIntent LocateStationIntent MarketQuoteIntent MelodyNoteIntent " +
        "NetFragmentFoundIntent NpcGreetIntent RespawnChoiceIntent SetEvaIntent ShipManeuverIntent ShipMoveIntent " +
        "SpeederImpactIntent TractorPullIntent UseStationIntent";

    private const string LandFirstLine = "@srv.flight.land_first";

    private readonly MemoryWorldRepository _repo = new(new SaveGamePaths(Path.GetTempPath(), "bbts_airgate_" + Guid.NewGuid().ToString("N")));
    private readonly RecordingTransport _transport = new();

    public void Dispose()
    {
        _transport.Dispose();
        _repo.Dispose();
    }

    [Fact]
    public void EveryIntent_IsInOneOfTheThreeLists()
    {
        var intents = SvGameServer.HandledIntentTypesForTest.Select(t => Activator.CreateInstance(t)!).ToList();

        Assert.Equal(GoesThrough, Names(intents.Where(SvGameServer.AirborneMayHandleForTest)));
        Assert.Equal(Quiet, Names(intents.Where(i => !SvGameServer.AirborneMayHandleForTest(i) && SvGameServer.AirborneDropsQuietlyForTest(i))));
        Assert.Equal(LandFirst, Names(intents.Where(i => !SvGameServer.AirborneMayHandleForTest(i) && !SvGameServer.AirborneDropsQuietlyForTest(i))));

        static string Names(IEnumerable<object> of) => string.Join(' ', of.Select(i => i.GetType().Name).OrderBy(n => n, StringComparer.Ordinal));
    }

    [Fact]
    public void SwitchingOff_AndDeclining_GoThrough_SwitchingOnAndAcceptingDoNot()
    {
        var pairs = new (object Yes, object No)[]
        {
            (new SetSeatedIntent { Active = false }, new SetSeatedIntent { Active = true }),
            (new SetJetpackIntent { Active = false }, new SetJetpackIntent { Active = true }),
            (new SetGlidingIntent { Active = false }, new SetGlidingIntent { Active = true }),
            (new TradeRespondIntent { Accept = false }, new TradeRespondIntent { Accept = true }),
            (new DockResponseIntent { Accept = false }, new DockResponseIntent { Accept = true }),
            (new DuelIntent { Action = "decline" }, new DuelIntent { Action = "accept" }),
            (new DuelIntent { Action = "end" }, new DuelIntent { Action = "challenge" }),
            (new NpcDialogChoiceIntent { ChoiceIndex = -1 }, new NpcDialogChoiceIntent { ChoiceIndex = 1 }),
            (new YieldIntent { Action = YieldIntent.ActionStatus }, new YieldIntent { Action = "collect" }),
        };

        Assert.All(pairs, p => Assert.True(SvGameServer.AirborneMayHandleForTest(p.Yes), p.Yes.GetType().Name));
        Assert.All(pairs, p => Assert.False(SvGameServer.AirborneMayHandleForTest(p.No), p.No.GetType().Name));
        Assert.True(SvGameServer.AirborneDropsQuietlyForTest(new UseStationIntent()));                       // letting go
        Assert.False(SvGameServer.AirborneDropsQuietlyForTest(new UseStationIntent { Station = "medbay" })); // asking for one
    }

    [Fact]
    public void ThePause_LetsADiveBeGivenUp_AndItsCloudsClose_NothingElseOfTheFlight()
    {
        Assert.True(SvGameServer.PausedMayHandleForTest(new CancelEntryIntent()));
        Assert.True(SvGameServer.PausedMayHandleForTest(new EntryCoverClosedIntent()));
        object[] waits =
        {
            new EnterAtmosphereIntent(), new LiftOffIntent(), new FlightPoseIntent(), new LandHereIntent(), new ClimbToOrbitIntent(),
            new PadApproachIntent(), new AtmosphereApproachIntent(),
        };
        Assert.All(waits, i => Assert.False(SvGameServer.PausedMayHandleForTest(i), i.GetType().Name));
    }

    [Fact]
    public void ARefusedIntent_SaysLandFirst_AtMostEveryTwoSeconds_AQuietOneNever()
    {
        var (server, ada) = Pilot();
        int Lines() => _transport.TextsTo(ada).Count(t => t == LandFirstLine);

        Send(server, ada, new FallDamageIntent());
        Send(server, ada, new MelodyNoteIntent());
        Assert.Equal(0, Lines());

        for (int i = 0; i < 5; i++)
        {
            Send(server, ada, new MineBlockIntent());
            Send(server, ada, new CraftIntent());
        }

        Assert.Equal(1, Lines());
        for (int i = 0; i < 12; i++)
        {
            server.Tick(0.2);
        }

        Send(server, ada, new PlaceBlockIntent());
        Assert.Equal(2, Lines());
    }

    [Fact]
    public void OnTheGround_NothingIsRefused()
    {
        var (server, ada) = Pilot();
        ada.Flight.Phase = AirFlightPhase.None;

        Send(server, ada, new MineBlockIntent());
        Send(server, ada, new CraftIntent());

        Assert.DoesNotContain(LandFirstLine, _transport.TextsTo(ada));
    }

    [Fact]
    public void AMove_IsOnlyASignOfLife()
    {
        var (server, ada) = Pilot();
        var at = ada.State.Position;
        float yaw = ada.State.Yaw;

        Send(server, ada, new MoveIntent { X = at.X + 1f, Y = at.Y, Z = at.Z, Yaw = yaw + 40f });

        Assert.Equal(at, ada.State.Position);
        Assert.Equal(yaw, ada.State.Yaw);
        Assert.DoesNotContain(LandFirstLine, _transport.TextsTo(ada));
    }

    [Fact]
    public void ABlockUnderThePilot_CannotBeMined()
    {
        var (server, ada) = Pilot();
        var cell = new Vector3i((int)MathF.Floor(ada.State.Position.X) + 1, (int)MathF.Floor(ada.State.Position.Y), (int)MathF.Floor(ada.State.Position.Z));
        var stone = TestContent.Shared.GetBlock("stone")!.NumericId;
        server.World.SetBlock(cell, stone);
        ada.State.GodMode = true; // digs anything at once

        Send(server, ada, new MineBlockIntent { X = cell.X, Y = cell.Y, Z = cell.Z });

        Assert.Equal(stone, server.World.GetBlock(cell));
    }

    private static void Send(SvGameServer server, PlayerSession who, object intent) => server.HandlePayloadForTest(who.ConnectionId, NetCodec.Encode(intent));

    private (SvGameServer Server, PlayerSession Ada) Pilot()
    {
        var config = new ServerConfig { WorldName = "airgate", Seed = 3, AutoSaveIntervalMinutes = 9999, PlaceStarterShip = false, ViewDistanceChunks = 1 }.Lean();
        var server = new SvGameServer(config, TestContent.Shared, _transport, _repo);
        server.Start();
        var ada = server.AddLocalPlayer("Ada");
        ada.State.AboardShip = false;
        ada.Flight.Phase = AirFlightPhase.Airborne;
        _transport.Sent.Clear();
        return (server, ada);
    }
}
