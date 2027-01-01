// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

using System.Reflection;
using System.Text;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

// The codec tests swap NetCodec.MessagePackSerializeOverride — a process-global hook — for a moment; any test class encoding
// a message at that moment (a server AddLocalPlayer, say) would throw "bad message". The sequential collection keeps every
// other class out of that moment (seen once on CI shard 3 against StationBodyIdentityTests, 2026-09-26).
[Collection(RealTimeSensitiveCollection.Name)]
public sealed class NetCodecTests
{
    private const string MessageNamespace =
        "BlocksBeyondTheStars.Networking.Messages";

    [Fact]
    public void TopLevelMessages_HaveExactlyOneNetCodecTag()
    {
        var topLevelMessages = GetTopLevelMessageTypes();

        var missing = topLevelMessages
            .Where(type => !NetCodec.RegisteredMessageTags.ContainsKey(type))
            .OrderBy(type => type.FullName)
            .ToArray();

        Assert.True(
            missing.Length == 0,
            "Top-level messages without a NetCodec tag: " +
            string.Join(", ", missing.Select(type => type.FullName)));
    }

    [Fact]
    public void EveryNetCodecTag_MapsToATopLevelMessage()
    {
        var topLevelMessages = GetTopLevelMessageTypes();

        var nonTopLevelRegistrations = NetCodec.RegisteredMessages
            .Where(entry => !topLevelMessages.Contains(entry.Value))
            .OrderBy(entry => entry.Key)
            .ToArray();

        Assert.True(
            nonTopLevelRegistrations.Length == 0,
            "NetCodec tags that do not map to top-level messages: " +
            string.Join(
                ", ",
                nonTopLevelRegistrations.Select(
                    entry => $"{entry.Key} -> {entry.Value.FullName}")));
    }
    private static readonly Dictionary<ushort, Type> ProtocolGoldenList = new()
    {
        [1] = typeof(JoinRequest),
        [2] = typeof(MoveIntent),
        [3] = typeof(MineBlockIntent),
        [4] = typeof(PlaceBlockIntent),
        [5] = typeof(CraftIntent),
        [6] = typeof(UnlockBlueprintIntent),
        [7] = typeof(SelectHotbarIntent),
        [8] = typeof(RequestStarMap),
        [9] = typeof(AdminCommandIntent),
        [10] = typeof(RequestMissions),
        [11] = typeof(AcceptMissionIntent),
        [12] = typeof(TurnInMissionIntent),
        [13] = typeof(CreateMissionIntent),
        [14] = typeof(DockRequestIntent),
        [15] = typeof(DockResponseIntent),
        [16] = typeof(UndockIntent),
        [17] = typeof(BuildShipModuleIntent),
        [18] = typeof(EnterSpaceIntent),
        [19] = typeof(LeaveSpaceIntent),
        [20] = typeof(FireWeaponIntent),
        [21] = typeof(AttackEntityIntent),
        [22] = typeof(UseStationIntent),
        [23] = typeof(SetAppearanceIntent),
        [24] = typeof(CraftShipIntent),
        [25] = typeof(SwitchShipIntent),
        [26] = typeof(ConsumeItemIntent),
        [27] = typeof(LootContainerIntent),
        [28] = typeof(ShipMoveIntent),
        [29] = typeof(DisassembleIntent),
        [30] = typeof(TradeRequestIntent),
        [31] = typeof(TradeRespondIntent),
        [32] = typeof(TradeOfferIntent),
        [33] = typeof(TradeConfirmIntent),
        [34] = typeof(TradeCancelIntent),
        [35] = typeof(ScanIntent),
        [36] = typeof(ScanEntityIntent),
        [37] = typeof(LoadRationIntent),
        [38] = typeof(TeleportToShipIntent),
        [39] = typeof(ToggleStealthIntent),
        [40] = typeof(BoardStationIntent),
        [41] = typeof(LeaveStationIntent),
        [42] = typeof(RepairWreckIntent),
        [43] = typeof(ClaimWreckIntent),
        [44] = typeof(TravelIntent),
        [45] = typeof(SetJetpackIntent),
        [46] = typeof(DoorInteractIntent),
        [47] = typeof(FallDamageIntent),
        [48] = typeof(ShootBlockIntent),

        [50] = typeof(JoinAccepted),
        [51] = typeof(JoinRejected),
        [52] = typeof(ChunkDataMessage),
        [53] = typeof(BlockChanged),
        [54] = typeof(InventoryUpdate),
        [55] = typeof(PlayerStateUpdate),
        [56] = typeof(CraftResult),
        [57] = typeof(ActionRejected),
        [58] = typeof(ServerMessage),
        [59] = typeof(ServerRules),
        [60] = typeof(RespawnNotice),
        [61] = typeof(StarMapData),
        [62] = typeof(MissionList),
        [63] = typeof(MissionResult),
        [64] = typeof(DockRequestNotice),
        [65] = typeof(DockStatus),
        [66] = typeof(ShipCombatStatus),
        [67] = typeof(SpaceState),
        [68] = typeof(SpaceEntityDestroyed),
        [69] = typeof(SpaceClosed),
        [70] = typeof(PlanetEnemyList),
        [71] = typeof(PlanetEnemyDefeated),
        [72] = typeof(ShipPlacement),
        [73] = typeof(ShipStations),
        [74] = typeof(PlayerPresence),
        [75] = typeof(PlayerLeft),
        [76] = typeof(OwnedShips),
        [77] = typeof(WorldEnvironment),
        [78] = typeof(CreatureList),
        [79] = typeof(ContainerList),
        [80] = typeof(TradeUpdate),
        [81] = typeof(TradeClosed),
        [82] = typeof(ScanResult),
        [83] = typeof(StationBoarded),
        [84] = typeof(NpcList),
        [85] = typeof(WreckRepairStatus),
        [86] = typeof(WorldReset),
        [87] = typeof(MiningProgress),
        [88] = typeof(PlanetPoiList),
        [89] = typeof(ChatIntent),
        [90] = typeof(ChatMessage),
        [91] = typeof(SaveGameIntent),
        [92] = typeof(TractorPullIntent),
        [93] = typeof(DoorList),
        [94] = typeof(SetEvaIntent),
        [95] = typeof(EnterShipIntent),
        [96] = typeof(ExitShipIntent),
        [97] = typeof(TradeKnowledgeIntent),
        [98] = typeof(DepositContainerIntent),
        [99] = typeof(UseGadgetIntent),
        [100] = typeof(BeaconList),
        [101] = typeof(SetBeaconLabelIntent),
        [102] = typeof(RequestLandingPadsIntent),
        [103] = typeof(LandingPadList),
        [104] = typeof(ShipTransitFx),
        [105] = typeof(SpaceShipDesign),
        [106] = typeof(StructureEditIntent),
        [107] = typeof(StructureBlockChanged),
        [108] = typeof(DeployStationCoreIntent),
        [109] = typeof(NpcGreetIntent),
        [110] = typeof(NpcGreeting),
        [111] = typeof(MoveItemIntent),
        [112] = typeof(OreScanResult),
        [113] = typeof(ShipAiLine),
        [114] = typeof(SkipOnboardingIntent),
        [115] = typeof(SetWorldRulesIntent),
        [116] = typeof(LandedShipState),
        [117] = typeof(HyperjumpSystemIntent),
        [118] = typeof(DataCubeList),
        [119] = typeof(UnlockGameIntent),
        [120] = typeof(GameUnlocks),
        [121] = typeof(MinigameResultIntent),
        [122] = typeof(BaseList),
        [123] = typeof(SetBaseNameIntent),
        [124] = typeof(SetStationNameIntent),
        [125] = typeof(TintCraftIntent),
        [126] = typeof(RequestAllianceListIntent),
        [127] = typeof(RequestAllianceIntent),
        [128] = typeof(AllianceResponseIntent),
        [129] = typeof(DissolveAllianceIntent),
        [130] = typeof(AllianceList),
        [131] = typeof(AllianceRequestNotice),
        [132] = typeof(SetFaceIntent),
        [133] = typeof(PlayerFace),
        [134] = typeof(BeamList),
        [135] = typeof(SetBeamNameIntent),
        [136] = typeof(BeamTeleportIntent),
        [137] = typeof(BeamTeleported),
        [138] = typeof(BeamFx),
        [139] = typeof(StoryStateMessage),
        [147] = typeof(StorySelectIntent),
        [140] = typeof(NetFragmentFoundIntent),
        [141] = typeof(NetFragmentRevealed),
        [142] = typeof(PlayerMemoryRevealed),
        [148] = typeof(NetFragmentList),
        [143] = typeof(GuardianSystemRevealed),
        [144] = typeof(CoreDialogueMessage),
        [145] = typeof(CoreDialogueChoiceIntent),
        [146] = typeof(CoreHackIntent),
        [149] = typeof(CoreHackProgress),
        [150] = typeof(SpaceWarpFx),
        [151] = typeof(RepairShipIntent),
        [152] = typeof(ShipRepairStatus),
        [153] = typeof(TameRespondIntent),
        [154] = typeof(TameProgress),
        [155] = typeof(TameResult),
        [156] = typeof(RequestCompanionsIntent),
        [157] = typeof(CompanionList),
        [158] = typeof(SetCompanionNameIntent),
        [159] = typeof(ReleaseCompanionIntent),
        [160] = typeof(ShapeCraftIntent),
        [161] = typeof(SpeederList),
        [162] = typeof(EnterSpeederIntent),
        [163] = typeof(ExitSpeederIntent),
        [164] = typeof(StowSpeederIntent),
        [165] = typeof(RefuelSpeederIntent),
        [166] = typeof(SpeederImpactIntent),
        [167] = typeof(SpeederFx),
        [168] = typeof(BumpReport),
        [169] = typeof(VoiceFrame),
        [170] = typeof(MoveCargoItemIntent),
        [171] = typeof(FloraRegrowStarted),
        [172] = typeof(FactoryList),
        [173] = typeof(ClaimStructureIntent),
        [174] = typeof(MaintenanceNotice),
        [175] = typeof(SetSpawnPointIntent),
        [176] = typeof(RespawnOptions),
        [177] = typeof(RespawnChoiceIntent),
        [178] = typeof(DiscoveryLog),
        [179] = typeof(BanditDemand),
        [180] = typeof(BanditResponseIntent),
        [181] = typeof(BanditEncounterResult),
        [182] = typeof(DiscardItemIntent),
        [183] = typeof(PauseIntent),
        [184] = typeof(PauseState),
        [185] = typeof(AchievementList),
        [186] = typeof(AchievementUnlocked),
        [187] = typeof(AchievementRewardDeferred),
        [188] = typeof(StructureMiningProgress),
        [189] = typeof(VegaJournal),
        [190] = typeof(SetSeatedIntent),
        [191] = typeof(PaintBlockIntent),
        [192] = typeof(PaintDesignData),
        [193] = typeof(PaintDesignList),
        [194] = typeof(CustomShapeCraftIntent),
        [195] = typeof(CustomShapeData),
        [196] = typeof(CustomShapeList),
        [197] = typeof(DropPacketList),
        [198] = typeof(SetBodyPaintIntent),
        [199] = typeof(PlayerBodyPaint),
        // 200 is retired (#2928, the never-used WeatherForecastRequest) — never reuse it.
        [201] = typeof(WeatherForecast),
        [202] = typeof(PaintCraftIntent),
        [203] = typeof(TradeRequestNotice),
        [204] = typeof(SetContainerFilterIntent),
        [205] = typeof(TeleportToPlayerIntent),
        [206] = typeof(StationsInReach),
        [207] = typeof(LocateStationIntent),
        [208] = typeof(StationLocation),
        [209] = typeof(SetLampIntent),
        [210] = typeof(LoreTextRevealed),
        [211] = typeof(ExploredMapData),
        [212] = typeof(CopyBuildIntent),
        [213] = typeof(BuildCodeResult),
        [214] = typeof(PasteBuildIntent),
        [215] = typeof(BuildPasteResult),
        [216] = typeof(NpcStandingList),
        [217] = typeof(RequestKnownNpcsIntent),
        [218] = typeof(KnownNpcList),
        [219] = typeof(SetNpcCallsIntent),
        [220] = typeof(StoryResolved),
        [221] = typeof(RequestStoryResolutionIntent),
        [222] = typeof(RelayNetworkState),
        [223] = typeof(ContributeRelayIntent),
        [224] = typeof(TalkToNpcIntent),
        [225] = typeof(NpcDialogState),
        [226] = typeof(NpcDialogChoiceIntent),
        [227] = typeof(SentryShot),
        [228] = typeof(FeedCompanionIntent),
        [229] = typeof(CrewActionIntent),
        [230] = typeof(CrewList),
        [231] = typeof(CrewInviteNotice),
        [232] = typeof(MarkerActionIntent),
        [233] = typeof(MarkerList),
        [234] = typeof(UninstallShipModuleIntent),
        [235] = typeof(RecallVehicleIntent),
        [236] = typeof(TransitLaunchDoneIntent),
        [237] = typeof(FarTerrainTileRequest),
        [238] = typeof(FarTerrainTile),
        [239] = typeof(FarTerrainWorldInfo),
        [241] = typeof(NoteActionIntent),
        [242] = typeof(NoteList),
        [243] = typeof(InterviewAnswerIntent),
        [244] = typeof(CreativeTakeItemIntent),
        [240] = typeof(SetStationZeroGIntent),

        // Extended ids (#1951)
        [256] = typeof(PublishWorldTextureIntent),
        [257] = typeof(RemoveWorldTextureIntent),
        [258] = typeof(WorldTextureData),
        [259] = typeof(WorldTextureList),
        [260] = typeof(SetToolLookIntent),
        [261] = typeof(PlayerToolLook),
        [262] = typeof(WorldFx),
        [263] = typeof(ThrowFoodIntent),
        [264] = typeof(CrystalNetList),
        [265] = typeof(CrystalDeviceList),
        [266] = typeof(SetCrystalDeviceIntent),
        [267] = typeof(SoundFx),
        [268] = typeof(EquipItemIntent),
        [269] = typeof(UnequipItemIntent),
        [270] = typeof(RailList),
        [271] = typeof(TrainList),
        [272] = typeof(EnterTrainIntent),
        [273] = typeof(ExitTrainIntent),
        [274] = typeof(SetTrainIntent),
        [275] = typeof(StowTrainIntent),
        [276] = typeof(PlanetScanIntent),
        [277] = typeof(PlanetScanResult),
        [278] = typeof(FxIntent),
        [279] = typeof(ActionFx),
        [280] = typeof(CreatureDefeated),
        [281] = typeof(SystemWeather),
        [282] = typeof(BioBook),
        [283] = typeof(BioLabIntent),
        [284] = typeof(BioLabResult),
        [285] = typeof(WormholeTransitIntent),
        [286] = typeof(LiftList),            // #2266
        [287] = typeof(CrystalDeviceDelta),  // #2267
        [288] = typeof(DiscardSampleIntent), // #2301
        [289] = typeof(SetGlidingIntent),    // #2296
        [290] = typeof(ReturnToShipIntent),  // #2286
        [291] = typeof(ReleaseRopeIntent),   // #2319
        [292] = typeof(OpenContainerIntent),     // #2436
        [293] = typeof(MoveContainerItemIntent), // #2436
        [294] = typeof(ContainerContents),       // #2436
        [295] = typeof(CutscenePlay),            // #2467
        [296] = typeof(CutsceneSeenIntent),      // #2467
        [297] = typeof(StoryPackIntent),         // #2466
        [298] = typeof(UiTutorialEvent),         // #2469
        [299] = typeof(ObjectiveList),           // #2471
        [300] = typeof(StoryPackStates),         // #2471
        [301] = typeof(CreatureMotionFrame),     // #2665
        [302] = typeof(RequestBaseResidentsIntent), // #2717
        [303] = typeof(BaseResidentList),        // #2717
        [304] = typeof(VisitShipIntent),         // #2723
        [305] = typeof(SetPlaceNameIntent),      // #2952
        [306] = typeof(EnemyLog),                // #2971
        [307] = typeof(PvpTargets),              // #2972
        [308] = typeof(DuelIntent),              // #2972
        [309] = typeof(DuelNotice),              // #2972
        [310] = typeof(TeleportToPointIntent),   // #2994
        [311] = typeof(YieldIntent),             // #2999
        [312] = typeof(YieldStatus),             // #2999
        [313] = typeof(SetFestivalPrefsIntent),  // #3021
        [314] = typeof(SetBasePadIntent),        // #3069
        [315] = typeof(OpenBagIntent),           // #3099
        [316] = typeof(MoveBagItemIntent),       // #3099
        [317] = typeof(BagContents),             // #3099
        [318] = typeof(FaunaRoster),             // #3245
        [319] = typeof(TraderDiscountInfo),      // #3292
        [320] = typeof(OpenCalendarDoorIntent),  // #3315
        [321] = typeof(FestivalCalendarState),   // #3315
        [322] = typeof(CosmeticUnlocks),         // #3315
        [323] = typeof(UseBlockIntent),          // #3345
        [324] = typeof(NoteSequence),            // #3345
        [325] = typeof(MelodyNoteIntent),        // #3346
        [326] = typeof(MelodyPuzzleState),       // #3346
        [327] = typeof(SetCompanionFollowIntent), // #3344
        [328] = typeof(BlueprintVisibility),     // #3350
        [330] = typeof(StoryMinigameStart),      // #3352
        [331] = typeof(StoryMinigameResultIntent), // #3352
        [332] = typeof(TalkToCompanionIntent),   // #3394
        [333] = typeof(GiveCompanionGearIntent), // #3398/#3399
        [334] = typeof(TakeCompanionGearIntent), // #3398/#3399
        [335] = typeof(LandmarkList),            // #3494/#3497
        [336] = typeof(AdminModeIntent),         // #3503
        [337] = typeof(AdminPanelIntent),        // #3505/#3506
        [338] = typeof(AdminRoster),             // #3505
        [339] = typeof(AdminJumpIntent),         // #3505
        [340] = typeof(AdminEventBacklog),       // #3506
        [341] = typeof(AdminEvent),              // #3506
        [342] = typeof(DirectChatIntent),        // #3507
        [343] = typeof(DirectChatMessage),       // #3507
        [344] = typeof(AdminReportList),         // #3508
        [345] = typeof(AdminReportAction),       // #3508
        [346] = typeof(CallAdminIntent),         // #3508
        [347] = typeof(PlayerReportIntent),      // #3508
        [348] = typeof(GuardianGiantStatus),     // #3676
        [349] = typeof(PlayerEmoteIntent),       // the feel pass: a player's emote
        [350] = typeof(PlayerEmote),             // … and what the others see (emotes, a flinch, the fall, the rise)
        [351] = typeof(ShipManeuverIntent),      // #3753/#3754
        [352] = typeof(SpaceHeavyShot),          // #3756
        [353] = typeof(CarryBlockIntent),        // #3766: a block lifted over the head
        [354] = typeof(ThrowBlockIntent),        // … and thrown
        [355] = typeof(PlaytestWatchIntent),     // the Test Pilot page: the game events a playtest task waits for
        [356] = typeof(PlaytestWatchAck),        // … the server watches them
        [357] = typeof(PlaytestEvent),           // … and reports the ones the player causes
        [358] = typeof(PlaceList),               // the lively places: the inhabited places of the current world
        [359] = typeof(NpcEmote),                // … and an NPC's gesture without a line
        [360] = typeof(GiveSampleToStationIntent), // #3870: a sample for a research station's archive
        [361] = typeof(BossStatus),              // #3901: the generic boss bar (the escort cruiser)
        [362] = typeof(OtherSideState),          // #3904: over there or not, the entry gate, the sound-block meter
        [363] = typeof(BeamWeaponIntent),        // #3898: a held-beam weapon's tick (the Guardian laser)
        [364] = typeof(OtherSideGates),          // #3906: the rune gates around a player who is over there
        [365] = typeof(PlacePosterIntent),       // #4140: hang a camera photo on a wall
        [366] = typeof(RemovePosterIntent),      // … and take it down
        [367] = typeof(PosterList),              // … the posters of a world or a ship, in pages
        [368] = typeof(PosterAdded),             // … one was hung
        [369] = typeof(PosterRemoved),           // … one came off
        [370] = typeof(IncidentState),           // #4152: a random mini event's client-side effect
        [371] = typeof(MarketQuoteIntent),       // #4231 the credit market: show me this counter
        [372] = typeof(MarketTradeIntent),       // … buy or sell at it
        [373] = typeof(MarketQuote),             // … the counter as this player sees it
        [374] = typeof(MarketTradeResult),       // … how a trade went
        [375] = typeof(TradeCreditsIntent),      // #4237: credits in the player-to-player trade
        [376] = typeof(EditSignIntent),          // #4249: a sign's new text
        [377] = typeof(BuildVehicleDesignIntent), // #4260 the vehicle workshop: build the box into my speeder/boat, or reset
        [378] = typeof(VehicleDesignList),       // … the player's own designs
        [379] = typeof(VehicleFireIntent),       // #4504 the Guardian speeder's laser trigger
        [380] = typeof(GuardianTrainStatus),     // #4507 the Guardian train: its phase and the blackout of a turn
        [381] = typeof(LightSwitchIntent),       // #4587 the light switch: flip, list, pick or drop a lamp
        [382] = typeof(LightSwitchLamps),        // … the lamps around it
        [383] = typeof(EditPinboardIntent),      // #4585: one change to a pinboard's notes
        [384] = typeof(LinkDoorKeyIntent),       // #4620: link the blank key in the hand to the own door
        [385] = typeof(DoorLockNames),           // … and what the locks are called
        [386] = typeof(EnterAtmosphereIntent),   // #4790 flying over a planet: dive into the atmosphere
        [387] = typeof(CancelEntryIntent),       // … turn back from it
        [388] = typeof(LiftOffIntent),           // … take off by hand
        [389] = typeof(FlightPoseIntent),        // … where the ship is
        [390] = typeof(LandHereIntent),          // … land on open ground
        [391] = typeof(PadApproachIntent),       // … land on a pad
        [392] = typeof(ClimbToOrbitIntent),      // … leave for orbit
        [393] = typeof(AtmosphereEntryState),    // … where a dive stands
        [394] = typeof(AirborneState),           // … the flight begins, is corrected, ends
        [395] = typeof(FlyingShips),             // … every ship in the air
        [396] = typeof(LandingSpotState),        // … the landing ring
        [397] = typeof(LandingGuide),            // … where to fly for the landing
        [398] = typeof(PadReservation),          // … a pad held from the air
        [399] = typeof(SeenFromAirData),         // … the map seen from above
        [400] = typeof(AtmosphereApproachIntent), // #4789: a body ahead, prepare its world
        [401] = typeof(BodyLandInfo),            // … its land for the far view
        [402] = typeof(WorldLoadProgress),       // … how far its world is
        [403] = typeof(EntryCoverClosedIntent),  // #4790: the clouds are closed, the world may change
        [404] = typeof(GuidedPathState),         // #4869: the guided path
        [405] = typeof(ShipNeighbour),           // #4897: who is in docking range of the own floating ship
    };

    // ---- Extended tags (#1951) ----

    [Fact]
    public void ExtendedId_TravelsAsMarkerPlusTwoBytes_OnTheNativePath()
    {
        var payload = WithMessagePack(() => NetCodec.Encode(new RemoveWorldTextureIntent { Key = "stone" }));

        Assert.Equal(NetCodec.ExtendedTag, payload[0]);
        Assert.Equal(257, payload[1] | (payload[2] << 8));
        var back = Assert.IsType<RemoveWorldTextureIntent>(NetCodec.Decode(payload));
        Assert.Equal("stone", back.Key);
    }

    [Fact]
    public void OneByteTags_KeepTheirFrame()
    {
        var payload = WithMessagePack(() => NetCodec.Encode(new SelectHotbarIntent()));

        Assert.Equal(7, payload[0]);
        Assert.IsType<SelectHotbarIntent>(NetCodec.Decode(payload));
    }

    [Fact]
    public void ExtendedId_RoundTripsThroughTheJsonEnvelope()
    {
        var json = NetCodec.EncodeJson(new RemoveWorldTextureIntent { Key = "stone" });

        Assert.Equal(255, json[0]);
        Assert.StartsWith("{\"tag\":257,", System.Text.Encoding.UTF8.GetString(json, 1, json.Length - 1));
        var back = Assert.IsType<RemoveWorldTextureIntent>(NetCodec.Decode(json));
        Assert.Equal("stone", back.Key);
    }

    [Fact]
    public void IsMessageType_ReadsExtendedIds_OnBothPaths()
    {
        var native = WithMessagePack(() => NetCodec.Encode(new WorldTextureList { Final = true }));
        var json = NetCodec.EncodeJson(new WorldTextureList { Final = true });

        Assert.True(NetCodec.IsMessageType<WorldTextureList>(native));
        Assert.True(NetCodec.IsMessageType<WorldTextureList>(json));
        Assert.False(NetCodec.IsMessageType<WorldTextureData>(native));
        Assert.False(NetCodec.IsMessageType<WorldTextureData>(json));
        Assert.False(NetCodec.IsMessageType<ChunkDataMessage>(native));
    }

    [Fact]
    public void UnknownOrMalformedExtendedFrames_AreDropped()
    {
        // An id nobody registered — what an OLDER peer's id looks like to us, and ours to it.
        Assert.Null(NetCodec.Decode(new byte[] { NetCodec.ExtendedTag, 0xFF, 0xFF, 0x80 }));
        // Truncated head.
        Assert.Null(NetCodec.Decode(new byte[] { NetCodec.ExtendedTag }));
        Assert.Null(NetCodec.Decode(new byte[] { NetCodec.ExtendedTag, 0x01 }));
        // An "extended" id inside the one-byte range is malformed, even though tag 7 exists.
        Assert.Null(NetCodec.Decode(new byte[] { NetCodec.ExtendedTag, 0x07, 0x00, 0x80 }));
        // JSON: beyond 16 bits, and the two framing bytes used as ids.
        Assert.Null(NetCodec.Decode(JsonFrame("{\"tag\":70000,\"body\":{}}")));
        Assert.Null(NetCodec.Decode(JsonFrame("{\"tag\":254,\"body\":{}}")));
        Assert.Null(NetCodec.Decode(JsonFrame("{\"tag\":255,\"body\":{}}")));
    }

    [Fact]
    public void VfxMessages_RoundTripOnBothPaths_AsExtendedIds()
    {
        // #2158/#2154: cosmetic messages on extended ids — an older peer reads them as an unknown id and drops them
        // (see UnknownOrMalformedExtendedFrames_AreDropped), so they needed no protocol bump.
        var intent = new FxIntent { Kind = 1, ItemKey = "laser_pistol", FromX = 1.5f, FromY = 65f, FromZ = -2f, ToX = 20f, ToY = 66f, ToZ = 4f, Hit = true };
        var relay = new ActionFx { PlayerId = "Alice", Kind = 5, ItemKey = "field_medkit", FromX = 3f, ToZ = 9f, Hit = true, Outcome = true };
        var defeat = new CreatureDefeated { Id = "c42", X = 10f, Y = 64f, Z = -7.5f };

        var nativeIntent = WithMessagePack(() => NetCodec.Encode(intent));
        Assert.Equal(NetCodec.ExtendedTag, nativeIntent[0]);
        Assert.Equal(278, nativeIntent[1] | (nativeIntent[2] << 8));

        foreach (var payload in new[] { nativeIntent, NetCodec.EncodeJson(intent) })
        {
            var back = Assert.IsType<FxIntent>(NetCodec.Decode(payload));
            Assert.Equal(1, back.Kind);
            Assert.Equal("laser_pistol", back.ItemKey);
            Assert.Equal((1.5f, 65f, -2f, 20f, 66f, 4f), (back.FromX, back.FromY, back.FromZ, back.ToX, back.ToY, back.ToZ));
            Assert.True(back.Hit);
        }

        foreach (var payload in new[] { WithMessagePack(() => NetCodec.Encode(relay)), NetCodec.EncodeJson(relay) })
        {
            var back = Assert.IsType<ActionFx>(NetCodec.Decode(payload));
            Assert.Equal(("Alice", (byte)5, "field_medkit", 3f, 9f), (back.PlayerId, back.Kind, back.ItemKey, back.FromX, back.ToZ));
            Assert.True(back.Hit);
            Assert.True(back.Outcome);
        }

        foreach (var payload in new[] { WithMessagePack(() => NetCodec.Encode(defeat)), NetCodec.EncodeJson(defeat) })
        {
            var back = Assert.IsType<CreatureDefeated>(NetCodec.Decode(payload));
            Assert.Equal(("c42", 10f, 64f, -7.5f), (back.Id, back.X, back.Y, back.Z));
        }
    }

    /// <summary>#4869: the guided path with content in it — the browser's codec path reads properties only.</summary>
    [Fact]
    public void GuidedPathState_RoundTripsOnBothPaths()
    {
        foreach (var encode in new Func<object, byte[]>[] { NetCodec.Encode, NetCodec.EncodeJson })
        {
            var back = Assert.IsType<GuidedPathState>(NetCodec.Decode(encode(new GuidedPathState
            {
                Available = true,
                Guided = true,
                Chosen = true,
                Section = "ch3",
                Orders = new[]
                {
                    new NetPathOrder
                    {
                        PackId = "vega_protocol", ChapterId = "ch3", StepId = "m_tools.2", TitleKey = "title", TextKey = "text",
                        TextArgs = new[] { "one" }, Targets = new[] { "craft:titanium_drill" }, Counts = new[] { 2 },
                    },
                },
                Helpful = new[] { "research:headlamp" },
                Earlier = new[] { "research:medkit" },
                OpenThemes = new[] { "shipyard" },
                QuestsThrough = new[] { "ship" },
            })));
            Assert.True(back is { Available: true, Guided: true, Chosen: true, Section: "ch3" });
            var order = Assert.Single(back.Orders);
            Assert.Equal(("vega_protocol", "ch3", "m_tools.2", "title", "text"), (order.PackId, order.ChapterId, order.StepId, order.TitleKey, order.TextKey));
            Assert.Equal(new[] { "one" }, order.TextArgs);
            Assert.Equal(new[] { "craft:titanium_drill" }, order.Targets);
            Assert.Equal(new[] { 2 }, order.Counts);
            Assert.Equal(new[] { "research:headlamp" }, back.Helpful);
            Assert.Equal(new[] { "research:medkit" }, back.Earlier);
            Assert.Equal(new[] { "shipyard" }, back.OpenThemes);
            Assert.Equal(new[] { "ship" }, back.QuestsThrough);
        }
    }
    /// <summary>#4789/#4790: the flight messages with content in them — nested land facts, lists, bitmaps — and the defaults that
    /// are not zero.</summary>
    [Fact]
    public void AtmosphereFlightMessages_RoundTripOnBothPaths()
    {
        foreach (var encode in new Func<object, byte[]>[] { NetCodec.Encode, NetCodec.EncodeJson })
        {
            var ships = Assert.IsType<FlyingShips>(NetCodec.Decode(encode(new FlyingShips
            {
                WorldId = 4,
                Ships = new[] { new NetFlyingShip { PlayerId = "ada", Name = "Ada", X = 1.5f, Y = 120f, Z = -8f, Yaw = 90f, Pitch = 5f, Roll = -3f, Speed = 40f } },
            })));
            Assert.Equal(4, ships.WorldId);
            var ship = Assert.Single(ships.Ships);
            Assert.Equal(("ada", "Ada", 1.5f, 120f, -8f, 90f, 5f, -3f, 40f), (ship.PlayerId, ship.Name, ship.X, ship.Y, ship.Z, ship.Yaw, ship.Pitch, ship.Roll, ship.Speed));

            var land = Assert.IsType<BodyLandInfo>(NetCodec.Decode(encode(new BodyLandInfo
            {
                GroundReady = true,
                Land = new FarTerrainWorldInfo { LocationId = "sys0-p1", Circumference = 6000, Pads = new[] { 1, 2, 3, 4, 5, 6, 7, 8 } },
            })));
            Assert.True(land.GroundReady);
            Assert.Equal("sys0-p1", land.Land.LocationId);
            Assert.Equal(new[] { 1, 2, 3, 4, 5, 6, 7, 8 }, land.Land.Pads);

            var seen = Assert.IsType<SeenFromAirData>(NetCodec.Decode(encode(new SeenFromAirData
            {
                BodyId = "sys0-p1",
                Cols = 47,
                Rows = 24,
                Cells = new byte[] { 1, 0, 128 },
                Added = new[] { 3, 900 },
            })));
            Assert.Equal((47, 24), (seen.Cols, seen.Rows));
            Assert.Equal(new byte[] { 1, 0, 128 }, seen.Cells);
            Assert.Equal(new[] { 3, 900 }, seen.Added);

            Assert.Equal(1f, Assert.IsType<AirborneState>(NetCodec.Decode(encode(new AirborneState()))).ShipFactor);
            Assert.Equal(-1, Assert.IsType<PadApproachIntent>(NetCodec.Decode(encode(new PadApproachIntent()))).PadIndex);
            Assert.Equal(-1, Assert.IsType<LandingGuide>(NetCodec.Decode(encode(new LandingGuide()))).PadIndex);
            Assert.Equal(-1, Assert.IsType<PadReservation>(NetCodec.Decode(encode(new PadReservation()))).PadIndex);

            var parked = Assert.IsType<LandedShipState>(NetCodec.Decode(encode(new LandedShipState
            {
                GearLegs = new[] { 1, 1, -1, 2 },
                GearCells = new[] { 3, -1, -1, 5, 0 },
                GearLadder = true,
            })));
            Assert.Equal(new[] { 1, 1, -1, 2 }, parked.GearLegs);
            Assert.Equal(new[] { 3, -1, -1, 5, 0 }, parked.GearCells);
            Assert.True(parked.GearLadder);
        }
    }

    [Fact]
    public void DockingVisit_RoundTripsOnBothPaths_AndItsAdditiveFieldsDefaultToOff()
    {
        // #2723: the visit request rides extended id 304; the host id, the guest's world owner and the server's "can visit"
        // flag survive both paths, and a message without them (an older peer) reads as "no visit".
        var visit = new VisitShipIntent { HostId = "Lena" };
        var native = WithMessagePack(() => NetCodec.Encode(visit));
        Assert.Equal(NetCodec.ExtendedTag, native[0]);
        Assert.Equal(304, native[1] | (native[2] << 8));
        foreach (var payload in new[] { native, NetCodec.EncodeJson(visit) })
        {
            Assert.Equal("Lena", Assert.IsType<VisitShipIntent>(NetCodec.Decode(payload)).HostId);
        }

        var reset = new WorldReset { PlanetType = "ship_interior", ShipOwnerId = "Lena" };
        var status = new DockStatus { Partner = "Lena", Docked = true, CanVisit = true };
        foreach (var payload in new[] { WithMessagePack(() => NetCodec.Encode(reset)), NetCodec.EncodeJson(reset) })
        {
            Assert.Equal("Lena", Assert.IsType<WorldReset>(NetCodec.Decode(payload)).ShipOwnerId);
        }

        foreach (var payload in new[] { WithMessagePack(() => NetCodec.Encode(status)), NetCodec.EncodeJson(status) })
        {
            Assert.True(Assert.IsType<DockStatus>(NetCodec.Decode(payload)).CanVisit);
        }

        Assert.Equal(string.Empty, new WorldReset().ShipOwnerId);
        Assert.False(new DockStatus().CanVisit);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(253, true)]
    [InlineData(254, false)] // the extended marker
    [InlineData(255, false)] // the JSON envelope marker
    [InlineData(256, true)]
    [InlineData(65535, true)]
    [InlineData(65536, false)]
    public void OnlyRealIdsAreRegistrable(int id, bool expected)
        => Assert.Equal(expected, NetCodec.IsRegistrableTag(id));

    /// <summary>#2928: tag 200 (the never-sent, never-handled WeatherForecastRequest) is retired, not free — an older
    /// peer still decodes 200 as that request, so a new message reusing the tag would silently arrive as it there.</summary>
    [Fact]
    public void RetiredTag200_StaysUnregistered()
        => Assert.False(NetCodec.RegisteredMessages.ContainsKey(200));

    private static byte[] JsonFrame(string json)
    {
        var body = System.Text.Encoding.UTF8.GetBytes(json);
        var payload = new byte[body.Length + 1];
        payload[0] = 255;
        System.Buffer.BlockCopy(body, 0, payload, 1, body.Length);
        return payload;
    }

    /// <summary>Runs <paramref name="encode"/> on the native path even when another test left the JSON fallback on.</summary>
    private static byte[] WithMessagePack(System.Func<byte[]> encode)
    {
        bool before = NetCodec.UseJsonEncoding;
        NetCodec.UseJsonEncoding = false;
        try
        {
            return encode();
        }
        finally
        {
            NetCodec.UseJsonEncoding = before;
        }
    }

    [Fact]
    public void RegisteredMessageTags_MatchProtocolGoldenList()
    {

        Assert.Equal(ProtocolGoldenList.Count, NetCodec.RegisteredMessages.Count);

        foreach (var (tag, expectedType) in ProtocolGoldenList)
        {
            Assert.True(
                NetCodec.RegisteredMessages.TryGetValue(tag, out var actualType),
                $"Expected NetCodec tag {tag} to be registered as {expectedType.Name}.");

            Assert.Equal(expectedType, actualType);
        }
    }

    [Fact]
    public void ProtocolGoldenList_ContainsExactlyAllTopLevelMessages()
    {

        var topLevelMessages = GetTopLevelMessageTypes();

        Assert.Equal(topLevelMessages.Count, ProtocolGoldenList.Count);
        Assert.Equal(topLevelMessages.Count, NetCodec.RegisteredMessages.Count);
    }

    [Fact]
    public void EveryRegisteredMessage_RoundTripsThroughMessagePack()
    {
        foreach (var type in NetCodec.RegisteredMessageTags.Keys)
        {
            var message = Activator.CreateInstance(type);

            Assert.NotNull(message);

            var decoded = NetCodec.Decode(NetCodec.Encode(message));

            Assert.NotNull(decoded);
            Assert.Equal(type, decoded.GetType());
        }
    }

    [Fact]
    public void NpcGreeting_IdKindGesture_RoundTrip_AndDefaultToALegacyGreeting()
    {
        // #2593: GreetingId, Kind and Gesture are ADDITIVE fields on tag 110 — no new tag, no protocol bump. A legacy greeting
        // (no fields) reads as id 0 (an older server), kind Addressed, no gesture; a populated one survives both codecs.
        var legacy = new NpcGreeting();
        Assert.Equal(0, legacy.GreetingId);
        Assert.Equal(NpcGreetingKinds.Addressed, legacy.Kind);
        Assert.Equal(NpcGestures.None, legacy.Gesture);

        var greeting = new NpcGreeting
        {
            NpcId = 12,
            Name = "Mira",
            Role = "settler",
            Text = "Hello, Justus!",
            GreetingId = 4711,
            Kind = NpcGreetingKinds.Passing,
            Gesture = NpcGestures.Wave,
            To = 31,
            Face = 7,
        };
        foreach (var payload in new[] { WithMessagePack(() => NetCodec.Encode(greeting)), NetCodec.EncodeJson(greeting) })
        {
            var back = Assert.IsType<NpcGreeting>(NetCodec.Decode(payload));
            Assert.Equal((12, "Mira", "settler", "Hello, Justus!"), (back.NpcId, back.Name, back.Role, back.Text));
            Assert.Equal(4711, back.GreetingId);
            Assert.Equal(NpcGreetingKinds.Passing, back.Kind);
            Assert.Equal(NpcGestures.Wave, back.Gesture);
            Assert.Equal((31, (byte)7), (back.To, back.Face)); // #4780, #4781
        }

        foreach (var payload in new[] { WithMessagePack(() => NetCodec.Encode(legacy)), NetCodec.EncodeJson(legacy) })
        {
            var back = Assert.IsType<NpcGreeting>(NetCodec.Decode(payload));
            Assert.Equal((0, (byte)0, (byte)0), (back.GreetingId, back.Kind, back.Gesture));
            Assert.Equal((0, (byte)0), (back.To, back.Face));
        }

        // The constants are the wire contract — pinned.
        Assert.Equal(
            new byte[] { 0, 1, 2, 3, 4, 5, 6 },
            new[]
            {
                NpcGreetingKinds.Addressed, NpcGreetingKinds.Passing, NpcGreetingKinds.Welcome, NpcGreetingKinds.Chatter,
                NpcGreetingKinds.Cheer, NpcGreetingKinds.Guest, NpcGreetingKinds.Alert,
            });
        Assert.Equal(new byte[] { 0, 1, 2, 3, 4 }, new[] { NpcGestures.None, NpcGestures.Wave, NpcGestures.Nod, NpcGestures.Cheer, NpcGestures.HandsUp }); // 4: #3769
    }

    [Fact]
    public void NetCreature_MotionFields_RoundTrip_AndDefaultToAGroundedWalker()
    {
        // #1333: the motion class + vertical state are ADDITIVE fields on the creature list — a legacy
        // NetCreature (no fields) must read as a grounded walker, and a populated one must survive the trip.
        var legacy = new NetCreature();
        Assert.Equal("walker", legacy.Motion);
        Assert.False(legacy.Airborne);
        Assert.False(legacy.Perched);
        Assert.Equal(0f, legacy.VertVel);

        var list = new CreatureList
        {
            Creatures = new[]
            {
                new NetCreature { Id = "c1", Motion = "flier", Airborne = false, Perched = true },
                new NetCreature { Id = "c2", Motion = "walker", Airborne = true, VertVel = 7.07f },
            },
        };
        var decoded = Assert.IsType<CreatureList>(NetCodec.Decode(NetCodec.Encode(list)));
        Assert.Equal("flier", decoded.Creatures[0].Motion);
        Assert.True(decoded.Creatures[0].Perched);
        Assert.False(decoded.Creatures[0].Airborne);
        Assert.Equal("walker", decoded.Creatures[1].Motion);
        Assert.True(decoded.Creatures[1].Airborne);
        Assert.Equal(7.07f, decoded.Creatures[1].VertVel, 3);
    }

    [Fact]
    public void NetCreature_GlidesFlag_RoundTrips_AndDefaultsToFalse()
    {
        // #1368: the server's ground-bird predicate rides along as an ADDITIVE flag so the client's local arc
        // integration uses the same glide factor — a legacy creature reads as a non-glider.
        Assert.False(new NetCreature().Glides);

        var list = new CreatureList
        {
            Creatures = new[]
            {
                new NetCreature { Id = "bird", Motion = "walker", HasWings = true, Glides = true, Airborne = true, VertVel = 5f },
                new NetCreature { Id = "titan", Motion = "walker", HasWings = true, Glides = false },
            },
        };
        var decoded = Assert.IsType<CreatureList>(NetCodec.Decode(NetCodec.Encode(list)));
        Assert.True(decoded.Creatures[0].Glides);
        Assert.False(decoded.Creatures[1].Glides);
        Assert.True(decoded.Creatures[1].HasWings); // wings alone no longer imply the glide
    }

    [Fact]
    public void NetCreature_HeadShapeAndLurking_RoundTrip_AndDefaultToABoxThatIsNotWaiting()
    {
        // #2009: both ADDITIVE — a legacy creature reads as a box-headed animal that is not lying in wait; a populated one
        // survives the trip on the creature list and the companion roster.
        var legacy = new NetCreature();
        Assert.Equal("Box", legacy.HeadShape);
        Assert.False(legacy.Lurking);
        Assert.Equal("Box", new NetCompanion().HeadShape);

        var list = new CreatureList
        {
            Creatures = new[]
            {
                new NetCreature { Id = "a", BodyPlan = "Arachnid", HeadShape = "Ziggurat", Lurking = true, Legs = 8, Size = 3.3f },
                new NetCreature { Id = "b", BodyPlan = "Standard" },
            },
        };
        var decoded = Assert.IsType<CreatureList>(NetCodec.Decode(NetCodec.Encode(list)));
        Assert.Equal("Ziggurat", decoded.Creatures[0].HeadShape);
        Assert.True(decoded.Creatures[0].Lurking);
        Assert.Equal(8, decoded.Creatures[0].Legs);
        Assert.Equal("Box", decoded.Creatures[1].HeadShape);
        Assert.False(decoded.Creatures[1].Lurking);

        var companions = new CompanionList { Companions = new[] { new NetCompanion { Id = "c", BodyPlan = "Arachnid", HeadShape = "Spire" } } };
        var decodedCompanions = Assert.IsType<CompanionList>(NetCodec.Decode(NetCodec.Encode(companions)));
        Assert.Equal("Spire", decodedCompanions.Companions[0].HeadShape);
    }

    [Fact]
    public void ShipRepairStatus_MissingCellList_RoundTrips_AndDefaultsToEmpty()
    {
        // #1368: the breach cells are ADDITIVE parallel arrays on the repair readout — a legacy status carries
        // none (the client then highlights nothing), a populated one survives the trip with its structure id.
        var legacy = new ShipRepairStatus();
        Assert.Equal(string.Empty, legacy.StructureId);
        Assert.Empty(legacy.MissingX);
        Assert.Empty(legacy.MissingY);
        Assert.Empty(legacy.MissingZ);

        var status = new ShipRepairStatus
        {
            Hull = 100f,
            HullMax = 100f,
            MissingCells = 2,
            NeedsRepair = true,
            StructureId = "ship:Host",
            MissingX = new[] { 1, 4 },
            MissingY = new[] { 0, 2 },
            MissingZ = new[] { 7, 3 },
        };
        var decoded = Assert.IsType<ShipRepairStatus>(NetCodec.Decode(NetCodec.Encode(status)));
        Assert.Equal("ship:Host", decoded.StructureId);
        Assert.Equal(new[] { 1, 4 }, decoded.MissingX);
        Assert.Equal(new[] { 0, 2 }, decoded.MissingY);
        Assert.Equal(new[] { 7, 3 }, decoded.MissingZ);
        Assert.Equal(2, decoded.MissingCells);
    }

    [Fact]
    public void JoinRequest_PreservesFieldsThroughMessagePackRoundTrip()
    {
        var original = new JoinRequest
        {
            ProtocolVersion = 123,
            PlayerName = "TestPlayer",
            Password = "secret",
            Token = "test-token",
            HostedToken = "host-token",
            Locale = "de",
            ViewDistanceChunks = 12,
        };

        var decoded = Assert.IsType<JoinRequest>(
            NetCodec.Decode(NetCodec.Encode(original)));

        Assert.Equal(original.ProtocolVersion, decoded.ProtocolVersion);
        Assert.Equal(original.PlayerName, decoded.PlayerName);
        Assert.Equal(original.Password, decoded.Password);
        Assert.Equal(original.Token, decoded.Token);
        Assert.Equal(original.HostedToken, decoded.HostedToken);
        Assert.Equal(original.Locale, decoded.Locale);
        Assert.Equal(original.ViewDistanceChunks, decoded.ViewDistanceChunks);
    }

    [Fact]
    public void EveryRegisteredMessage_RoundTripsThroughJson()
    {
        foreach (var type in NetCodec.RegisteredMessageTags.Keys)
        {
            var message = Activator.CreateInstance(type);

            Assert.NotNull(message);

            var payload = NetCodec.EncodeJson(message);
            var decoded = NetCodec.Decode(payload);

            Assert.NotNull(decoded);
            Assert.Equal(type, decoded.GetType());
        }
    }

    [Fact]
    public void JoinRequest_PreservesFieldsThroughJsonRoundTrip()
    {
        var original = new JoinRequest
        {
            ProtocolVersion = 123,
            PlayerName = "TestPlayer",
            Password = "secret",
            Token = "test-token",
            HostedToken = "host-token",
            Locale = "de",
            ViewDistanceChunks = 12,
        };

        var decoded = Assert.IsType<JoinRequest>(
            NetCodec.Decode(NetCodec.EncodeJson(original)));

        Assert.Equal(original.ProtocolVersion, decoded.ProtocolVersion);
        Assert.Equal(original.PlayerName, decoded.PlayerName);
        Assert.Equal(original.Password, decoded.Password);
        Assert.Equal(original.Token, decoded.Token);
        Assert.Equal(original.HostedToken, decoded.HostedToken);
        Assert.Equal(original.Locale, decoded.Locale);
        Assert.Equal(original.ViewDistanceChunks, decoded.ViewDistanceChunks);
    }

    [Fact]
    public void MutatedMessagePackPayload_NeverThrows()
    {
        foreach (var type in NetCodec.RegisteredMessageTags.Keys)
        {
            var message = Activator.CreateInstance(type);

            Assert.NotNull(message);

            var original = NetCodec.Encode(message);

            // Truncate the payload at every possible boundary after the tag.
            for (int length = 0; length < original.Length; length++)
            {
                var truncated = original[..length];

                var exception = Record.Exception(() => NetCodec.Decode(truncated));

                Assert.Null(exception);
            }

            // Flip each byte individually.
            for (int index = 0; index < original.Length; index++)
            {
                var mutated = (byte[])original.Clone();
                mutated[index] ^= 0xFF;

                var exception = Record.Exception(() => NetCodec.Decode(mutated));

                Assert.Null(exception);
            }
        }
    }

    [Fact]
    public void TruncatedJsonEnvelope_NeverThrows()
    {
        var original = NetCodec.EncodeJson(
            new JoinRequest
            {
                ProtocolVersion = 123,
                PlayerName = "TestPlayer",
                Locale = "en",
            });

        // JSON envelope uses the dedicated tag 255.
        Assert.Equal(255, original[0]);

        // Try every truncated prefix, including the tag-only payload.
        for (int length = 0; length < original.Length; length++)
        {
            var truncated = original[..length];

            var exception = Record.Exception(() => NetCodec.Decode(truncated));

            Assert.Null(exception);
        }
    }

    [Fact]
    public void MalformedJsonEnvelopes_AreRejectedWithoutThrowing()
    {
        var malformedPayloads = new[]
        {
            new byte[] { 255 },
            JsonPayload("{"),
            JsonPayload("{\"body\":{}}"),
            JsonPayload("{\"tag\":1}"),
            JsonPayload("{\"tag\":\"not-a-number\",\"body\":{}}"),
            JsonPayload("{\"tag\":65536,\"body\":{}}"), // beyond the 16-bit extended range (#1951)
            JsonPayload("{\"tag\":60000,\"body\":{}}"), // a valid extended id nobody registered
            JsonPayload("{\"tag\":254,\"body\":{}}"),
            JsonPayload("{\"tag\":1,\"body\":{"),
        };

        foreach (var payload in malformedPayloads)
        {
            var exception = Record.Exception(() => NetCodec.Decode(payload));

            Assert.Null(exception);
            Assert.Null(NetCodec.Decode(payload));
        }
    }

    private static byte[] JsonPayload(string json)
    {
        var body = Encoding.UTF8.GetBytes(json);
        var payload = new byte[body.Length + 1];
        payload[0] = 255;
        Buffer.BlockCopy(body, 0, payload, 1, body.Length);
        return payload;
    }

    [Fact]
    public void DeeplyNestedJsonBody_IsRejectedWithoutThrowing()
    {
        const int depth = 100;

        var body = new StringBuilder();

        for (int i = 0; i < depth; i++)
        {
            body.Append("{\"nested\":");
        }

        body.Append("{}");

        for (int i = 0; i < depth; i++)
        {
            body.Append('}');
        }

        var json =
            "{\"tag\":1,\"body\":" +
            body +
            "}";

        var jsonBytes = Encoding.UTF8.GetBytes(json);
        var payload = new byte[jsonBytes.Length + 1];

        payload[0] = 255;
        Buffer.BlockCopy(jsonBytes, 0, payload, 1, jsonBytes.Length);

        var exception = Record.Exception(() => NetCodec.Decode(payload));

        Assert.Null(exception);
        Assert.Null(NetCodec.Decode(payload));
    }

    [Fact]
    public void MutatedJsonPayload_NeverThrows()
    {
        var original = NetCodec.EncodeJson(
            new JoinRequest
            {
                ProtocolVersion = 123,
                PlayerName = "TestPlayer",
                Locale = "en",
            });

        Assert.Equal(255, original[0]);

        // Truncate at every possible boundary.
        for (int length = 0; length < original.Length; length++)
        {
            var truncated = original[..length];

            var exception = Record.Exception(() => NetCodec.Decode(truncated));

            Assert.Null(exception);
        }

        // Flip every byte individually.
        for (int index = 0; index < original.Length; index++)
        {
            var mutated = (byte[])original.Clone();
            mutated[index] ^= 0xFF;

            var exception = Record.Exception(() => NetCodec.Decode(mutated));

            Assert.Null(exception);
        }
    }

    /// <summary>Messages of their own that another message carries as well: <see cref="BodyLandInfo"/> holds the facts of a body's
    /// land in the form the current world's come in.</summary>
    private static readonly HashSet<Type> AlsoCarriedByAnotherMessage = new() { typeof(FarTerrainWorldInfo) };

    private static HashSet<Type> GetTopLevelMessageTypes()
    {
        var messageTypes = GetMessageTypes();
        var referencedTypes = new HashSet<Type>();

        foreach (var messageType in messageTypes)
        {
            foreach (var property in messageType.GetProperties(
                         BindingFlags.Instance | BindingFlags.Public))
            {
                CollectMessageTypes(property.PropertyType, referencedTypes);
            }
        }

        return messageTypes
            .Where(type => !referencedTypes.Contains(type) || AlsoCarriedByAnotherMessage.Contains(type))
            .ToHashSet();
    }

    private static Type[] GetMessageTypes()
    {
        return typeof(NetCodec).Assembly
            .GetTypes()
            .Where(type =>
                type.IsClass &&
                !type.IsAbstract &&
                type.Namespace != null &&
                (type.Namespace == MessageNamespace ||
                 type.Namespace.StartsWith(
                     MessageNamespace + ".",
                     StringComparison.Ordinal)))
            .ToArray();
    }

    private static void CollectMessageTypes(
        Type type,
        HashSet<Type> referencedTypes)
    {
        if (type.IsArray)
        {
            CollectMessageTypes(type.GetElementType()!, referencedTypes);
            return;
        }

        if (type.IsGenericType)
        {
            foreach (var argument in type.GetGenericArguments())
            {
                CollectMessageTypes(argument, referencedTypes);
            }
        }

        if (type.Namespace == MessageNamespace ||
            (type.Namespace?.StartsWith(
                MessageNamespace + ".",
                StringComparison.Ordinal) ?? false))
        {
            if (type.IsClass)
            {
                referencedTypes.Add(type);
            }
        }
    }

    // ---------------- #1250: a broken formatter factory must not mute the whole client ----------------

    [Fact]
    public void Encode_FallsOverToTheJsonEnvelope_WhenTheFormatterFactoryIsBroken()
    {
        // The macOS crash: Mono's Reflection.Emit could not create MessagePack's dynamic assembly (getcwd EACCES),
        // the failure is cached in the resolver, and every later send throws the same TypeInitializationException.
        Exception? reported = null;
        Action<Exception> onFallback = e => reported = e;
        NetCodec.MessagePackFallbackActivated += onFallback;
        NetCodec.MessagePackSerializeOverride = (_, _) => throw new MessagePack.MessagePackSerializationException(
            "Failed to serialize RequestStarMap value.",
            new TypeInitializationException("FormatterCache`1", new UnauthorizedAccessException("Access to the path is denied.")));
        try
        {
            var payload = NetCodec.Encode(new RequestStarMap());

            Assert.True(NetCodec.UseJsonEncoding);
            Assert.IsType<UnauthorizedAccessException>(reported?.GetBaseException());
            Assert.Equal(255, payload[0]); // the JSON envelope tag — every receiver decodes it
            Assert.IsType<RequestStarMap>(NetCodec.Decode(payload));

            // From here on MessagePack is never consulted again for this process.
            NetCodec.MessagePackSerializeOverride = (_, _) => throw new InvalidOperationException("MessagePack must not be used after the fallback");
            var move = Assert.IsType<MoveIntent>(NetCodec.Decode(NetCodec.Encode(new MoveIntent { X = 3f, Yaw = 90f })));
            Assert.Equal(3f, move.X);
        }
        finally
        {
            NetCodec.MessagePackSerializeOverride = null;
            NetCodec.MessagePackFallbackActivated -= onFallback;
            NetCodec.UseJsonEncoding = false;
        }
    }

    [Fact]
    public void Encode_KeepsMessagePack_WhenOnlyOneMessageFailsToSerialize()
    {
        // A per-message failure (bad payload, not a broken factory) must surface to the caller as before, and
        // must NOT flip the codec into JSON for everyone.
        NetCodec.MessagePackSerializeOverride = (_, _) => throw new MessagePack.MessagePackSerializationException("bad message");
        try
        {
            Assert.Throws<MessagePack.MessagePackSerializationException>(() => NetCodec.Encode(new RequestStarMap()));
            Assert.False(NetCodec.UseJsonEncoding);
        }
        finally
        {
            NetCodec.MessagePackSerializeOverride = null;
        }
    }
}
