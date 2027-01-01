// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The server → client message table behind <c>Dispatch</c> (#2894): every state message the client acts on and the
    /// typed event it raises, registered once per process. <c>Dispatch</c> looks the message's exact type up here; an
    /// unknown tag (decoded to null) or a type without an entry is ignored, as the former type-pattern <c>switch</c> did.
    /// </summary>
    public sealed partial class NetworkClient
    {
        /// <summary>The enemies this player has met (#2971), for the Codex's "Enemies" chapter: the full list on join, then a
        /// one-key delta per first meeting.</summary>
        public event Action<EnemyLog>? EnemyLogReceived;

        /// <summary>Another player's figure plays an emote or shows a body state (<see cref="PlayerEmotes"/>): a wave, a
        /// dance, a flinch, the fall.</summary>
        public event Action<PlayerEmote>? PlayerEmoteReceived;

        /// <summary>The server answered a playtest watch list (<see cref="SendPlaytestWatch"/>): it reports playtest
        /// events, and these are the patterns it watches. An older server never answers.</summary>
        public event Action<PlaytestWatchAck>? PlaytestWatchAckReceived;

        /// <summary>A watched game event this player caused — a step of the playtest task may count it.</summary>
        public event Action<PlaytestEvent>? PlaytestEventReceived;

        /// <summary>The Test Pilot page: asks the server to report the game events the playtest task waits for (keys of
        /// <c>GameEventKeys</c> or prefix patterns; an empty list ends the watch). Cheap and safe to send always — the
        /// server stores and pays nothing, an older server drops the tag.</summary>
        public void SendPlaytestWatch(IEnumerable<string> patterns)
        {
            var message = new PlaytestWatchIntent();
            foreach (string pattern in patterns ?? Array.Empty<string>())
            {
                message.Patterns.Add(pattern);
            }

            Send(message);
        }

        /// <summary>Plays one of the player's emotes (<see cref="PlayerEmotes"/>) for the players nearby; the server
        /// checks the id and the pace.</summary>
        public void SendEmote(byte emote) => Send(new PlayerEmoteIntent { Emote = emote });

        /// <summary>#3756: a hostile's heavy shot starts charging, or fires (hit or miss).</summary>
        public event Action<SpaceHeavyShot>? SpaceHeavyShotReceived;

        /// <summary>#3901: a boss fight's bar — name, health, shield, phase; the last one of a fight has <c>Active</c> false.</summary>
        public event Action<BossStatus>? BossStatusReceived;

        /// <summary>#3904: where this player stands — on the other side or not (<c>Over</c>), why it changed (<c>Reason</c>,
        /// <c>OtherSideReasons</c>), the entry gate's marker and the sound-block meter. Sent at the join and on every change.</summary>
        public event Action<OtherSideState>? OtherSideStateReceived;

        /// <summary>#3906: the rune gates around this player while over there (each with its centre, whether a crack runs
        /// through it and whether it is the entry gate); an empty list at the return.</summary>
        public event Action<OtherSideGates>? OtherSideGatesReceived;

        /// <summary>#4507: the Guardian train's phase changed, or it turns round while chased (a blackout above 0).</summary>
        public event Action<GuardianTrainStatus>? GuardianTrainStatusReceived;

        /// <summary>#3753: the pilot rolls (to the right, or to the left) — the server opens the evade window if its
        /// cooldown allows, and shows the roll to the other pilots.</summary>
        public void SendShipRoll(bool right = true) => Send(new ShipManeuverIntent { Kind = ShipManeuverKinds.Roll, On = right });

        /// <summary>#3754: the pilot switches the boost on or off — the server runs its own charge.</summary>
        public void SendShipBoost(bool on) => Send(new ShipManeuverIntent { Kind = ShipManeuverKinds.Boost, On = on });

        /// <summary>The species of the world just entered (#3245), once per world entry, after its <c>WorldReset</c> (or the
        /// join) and its first <c>WorldEnvironment</c> — the roster the distant-fauna scheduler (<see cref="DistantFauna"/>)
        /// lets call from far away. Empty for a world without fauna.</summary>
        public event Action<FaunaRoster>? FaunaRosterReceived;

        /// <summary>#3292: the trader discount this player trades with changed (the flower set — their own or an ally's
        /// near them). The value itself stays in <see cref="TraderDiscountPercent"/>.</summary>
        public event Action<TraderDiscountInfo>? TraderDiscountReceived;

        /// <summary>#3292: the trader discount in whole percent as the server last said (0 = none, and on every join);
        /// the trade screen shows it as the flower badge. The prices themselves come with the server's quote
        /// (<c>MarketQuote</c>), the discount already taken off.</summary>
        public int TraderDiscountPercent { get; private set; }

        /// <summary>#3292: the ally whose flowers give the discount, or empty (the player's own gear, or none).</summary>
        public string TraderDiscountFrom { get; private set; } = string.Empty;

        /// <summary>#3292: <see cref="TraderDiscountPercent"/> as a fraction (0..1, <c>MarketPricing.FromPercent</c>).</summary>
        public float TraderDiscount => BlocksBeyondTheStars.Shared.Definitions.MarketPricing.FromPercent(TraderDiscountPercent);

        /// <summary>
        /// Server → client message type → the typed event it raises, built once per process. No reflection, so IL2CPP
        /// and managed stripping in the Unity player cannot remove anything. The lookup is by the message's exact type,
        /// which equals the former type-pattern switch because every registered message class is sealed and none
        /// derives from another.
        /// </summary>
        private static readonly Dictionary<Type, Action<NetworkClient, object>> MessageHandlers = BuildMessageHandlers();

        /// <summary>Registers one typed handler. <c>Add</c>, not the indexer: a type registered twice throws at type
        /// initialisation instead of silently replacing the first handler.</summary>
        private static void On<T>(Dictionary<Type, Action<NetworkClient, object>> map, Action<NetworkClient, T> handler)
            where T : class
            => map.Add(typeof(T), (client, message) => handler(client, (T)message));

        /// <summary>One registration per handled message, in the order the switch listed them.</summary>
        private static Dictionary<Type, Action<NetworkClient, object>> BuildMessageHandlers()
        {
            var map = new Dictionary<Type, Action<NetworkClient, object>>(140);
            On<JoinAccepted>(map, (c, m) => c.HandleJoinAccepted(m));
            On<JoinRejected>(map, (c, m) => c.JoinRejected?.Invoke(m));
            On<ChunkDataMessage>(map, (c, m) =>
            {
                if (c._worldOrder.Accept(m.WorldId, m))
                {
                    c.ChunkReceived?.Invoke(m);
                }
            });
            On<BlockChanged>(map, (c, m) =>
            {
                if (c._worldOrder.Accept(m.WorldId, m))
                {
                    c.BlockChanged?.Invoke(m);
                }
            });
            On<FarTerrainWorldInfo>(map, (c, m) => c.FarTerrainWorldInfoReceived?.Invoke(m)); // #1820
            On<FarTerrainTile>(map, (c, m) =>
            {
                // #1821: another world's tile is simply dropped — the far view re-asks per world
                if (m.WorldId == 0 || m.WorldId == c.CurrentWorldId)
                {
                    c.FarTerrainTileReceived?.Invoke(m);
                }
            });
            On<InventoryUpdate>(map, (c, m) => c.InventoryUpdated?.Invoke(m));
            On<PlayerStateUpdate>(map, (c, m) => c.HandlePlayerStateUpdate(m)); // #3503: the own role and admin mode first
            On<CraftResult>(map, (c, m) => c.CraftCompleted?.Invoke(m));
            On<ActionRejected>(map, (c, m) => c.ActionRejected?.Invoke(m));
            On<ServerMessage>(map, (c, m) => c.ServerMessageReceived?.Invoke(m));
            On<MaintenanceNotice>(map, (c, m) => c.MaintenanceNoticeReceived?.Invoke(m));
            On<DockRequestNotice>(map, (c, m) => c.DockRequested?.Invoke(m));
            On<TradeRequestNotice>(map, (c, m) => c.TradeRequested?.Invoke(m));
            On<DockStatus>(map, (c, m) => c.DockStatusChanged?.Invoke(m));
            On<ShipCombatStatus>(map, (c, m) => c.ShipCombatStatusChanged?.Invoke(m));
            On<SpaceState>(map, (c, m) => c.HandleSpaceState(m)); // #4922: the kept rocks filled in first
            On<SpaceShipDesign>(map, (c, m) => c.HandleSpaceShipDesign(m)); // #4922: a rock's recipe built first
            On<StructureBlockChanged>(map, (c, m) => c.HandleStructureBlockChanged(m)); // #4921: a crater cell by cell
            On<StructureMiningProgress>(map, (c, m) => c.StructureMiningProgressReceived?.Invoke(m));
            On<LandedShipState>(map, (c, m) => c.LandedShipReceived?.Invoke(m));
            On<SpaceEntityDestroyed>(map, (c, m) => c.SpaceEntityDestroyed?.Invoke(m));
            On<SpaceClosed>(map, (c, m) => c.SpaceClosed?.Invoke(m));
            On<SpaceWarpFx>(map, (c, m) => c.SpaceWarpReceived?.Invoke(m));
            On<StationBoarded>(map, (c, m) => c.StationBoardedReceived?.Invoke(m));
            On<PlanetEnemyList>(map, (c, m) => c.PlanetEnemiesReceived?.Invoke(m));
            On<PlanetEnemyDefeated>(map, (c, m) => c.PlanetEnemyDefeated?.Invoke(m));
            On<GuardianGiantStatus>(map, (c, m) => c.GuardianGiantStatusReceived?.Invoke(m)); // #3676
            On<SentryShot>(map, (c, m) => c.SentryShotReceived?.Invoke(m));
            On<CreatureList>(map, (c, m) => c.CreaturesReceived?.Invoke(m));
            On<CreatureMotionFrame>(map, (c, m) => c.CreatureMotionReceived?.Invoke(m));
            On<WorldFx>(map, (c, m) => c.WorldFxReceived?.Invoke(m));
            On<ActionFx>(map, (c, m) => c.ActionFxReceived?.Invoke(m)); // #2158
            On<CreatureDefeated>(map, (c, m) => c.CreatureDefeatedReceived?.Invoke(m)); // #2154
            On<ContainerList>(map, (c, m) => c.ContainersReceived?.Invoke(m));
            On<ContainerContents>(map, (c, m) => c.ContainerContentsReceived?.Invoke(m)); // #2436
            On<BagContents>(map, (c, m) => c.BagContentsReceived?.Invoke(m)); // #3099
            On<DropPacketList>(map, (c, m) => c.DropPacketsReceived?.Invoke(m));
            On<ShipPlacement>(map, (c, m) => c.ShipPlacementReceived?.Invoke(m));
            On<ShipStations>(map, (c, m) => c.ShipStationsReceived?.Invoke(m));
            On<StationsInReach>(map, (c, m) => c.StationsInReachReceived?.Invoke(m));
            On<StationLocation>(map, (c, m) => c.StationLocationReceived?.Invoke(m));
            On<PlanetPoiList>(map, (c, m) => c.PlanetPoisReceived?.Invoke(m));
            On<BeaconList>(map, (c, m) => c.BeaconsReceived?.Invoke(m));
            On<BeamList>(map, (c, m) => c.BeamsReceived?.Invoke(m));
            On<CrystalNetList>(map, (c, m) => c.CrystalNetsReceived?.Invoke(m));
            On<CrystalDeviceList>(map, (c, m) => c.CrystalDevicesReceived?.Invoke(m));
            On<CrystalDeviceDelta>(map, (c, m) => c.CrystalDeviceDeltaReceived?.Invoke(m));
            On<LiftList>(map, (c, m) => c.LiftsReceived?.Invoke(m));
            On<SoundFx>(map, (c, m) => c.SoundFxReceived?.Invoke(m));
            On<NoteSequence>(map, (c, m) => c.NoteSequenceReceived?.Invoke(m)); // #3345
            On<MelodyPuzzleState>(map, (c, m) => c.MelodyPuzzleStateReceived?.Invoke(m)); // #3346
            On<BioBook>(map, (c, m) => c.BioBookReceived?.Invoke(m));
            On<BioLabResult>(map, (c, m) => c.BioLabResultReceived?.Invoke(m));
            On<BeamTeleported>(map, (c, m) => c.BeamTeleportedReceived?.Invoke(m));
            On<BeamFx>(map, (c, m) => c.BeamFxReceived?.Invoke(m));
            On<BaseList>(map, (c, m) => c.BasesReceived?.Invoke(m));
            On<LandingPadList>(map, (c, m) => c.LandingPadsReceived?.Invoke(m));
            On<SystemWeather>(map, (c, m) => c.SystemWeatherReceived?.Invoke(m));
            On<ShipTransitFx>(map, (c, m) => c.ShipTransitReceived?.Invoke(m));
            On<ChatMessage>(map, (c, m) => c.ChatReceived?.Invoke(m));
            On<VoiceFrame>(map, (c, m) => c.VoiceReceived?.Invoke(m));
            On<StarMapData>(map, (c, m) => c.StarMapReceived?.Invoke(m));
            On<MissionList>(map, (c, m) => c.MissionsReceived?.Invoke(m));
            On<MissionResult>(map, (c, m) => c.MissionResultReceived?.Invoke(m));
            On<RespawnNotice>(map, (c, m) => c.RespawnNoticeReceived?.Invoke(m));
            On<RespawnOptions>(map, (c, m) => c.RespawnOptionsReceived?.Invoke(m));
            On<PauseState>(map, (c, m) => c.PauseStateReceived?.Invoke(m));
            On<ServerRules>(map, (c, m) => c.ServerRulesReceived?.Invoke(m));
            On<PlayerPresence>(map, (c, m) => c.PlayerPresenceReceived?.Invoke(m));
            On<PlayerLeft>(map, (c, m) => c.PlayerLeftReceived?.Invoke(m));
            On<PlayerFace>(map, (c, m) => c.PlayerFaceReceived?.Invoke(m));
            On<PlayerBodyPaint>(map, (c, m) => c.PlayerBodyPaintReceived?.Invoke(m));
            On<PlayerToolLook>(map, (c, m) => c.PlayerToolLookReceived?.Invoke(m));
            On<PaintDesignData>(map, (c, m) => c.PaintDesignReceived?.Invoke(m));
            On<PaintDesignList>(map, (c, m) => c.PaintDesignListReceived?.Invoke(m));
            On<CustomShapeData>(map, (c, m) => c.CustomShapeReceived?.Invoke(m));
            On<CustomShapeList>(map, (c, m) => c.CustomShapeListReceived?.Invoke(m));
            On<WorldTextureData>(map, (c, m) => c.WorldTextureReceived?.Invoke(m));
            On<WorldTextureList>(map, (c, m) => c.WorldTextureListReceived?.Invoke(m));
            On<OwnedShips>(map, (c, m) => c.OwnedShipsReceived?.Invoke(m));
            On<WorldEnvironment>(map, (c, m) => c.WorldEnvironmentReceived?.Invoke(m));
            On<FaunaRoster>(map, (c, m) => c.FaunaRosterReceived?.Invoke(m)); // #3245
            On<TraderDiscountInfo>(map, (c, m) => c.HandleTraderDiscount(m)); // #3292
            On<FestivalCalendarState>(map, (c, m) => c.HandleCalendarState(m)); // #3315
            On<CosmeticUnlocks>(map, (c, m) => c.HandleCosmeticUnlocks(m)); // #3315
            On<StoryMinigameStart>(map, (c, m) => c.StoryMinigameStartReceived?.Invoke(m)); // #3352 the note-key minigame of a Song Disc
            On<IncidentState>(map, (c, m) => c.IncidentStateReceived?.Invoke(m)); // #4152 an incident's client effect
            On<MarketQuote>(map, (c, m) => c.MarketQuoteReceived?.Invoke(m)); // #4231 a counter of the credit market
            On<MarketTradeResult>(map, (c, m) => c.MarketTradeResultReceived?.Invoke(m)); // #4231/#4232
            On<BlueprintVisibility>(map, (c, m) => c.HandleBlueprintVisibility(m)); // #3350
            On<WorldReset>(map, (c, m) => c.HandleWorldReset(m));
            On<NpcList>(map, (c, m) => c.NpcsReceived?.Invoke(m));
            On<DoorList>(map, (c, m) => c.HandleDoorList(m));
            On<DoorLockNames>(map, (c, m) => c.DoorLocks.Apply(m)); // #4620
            On<DataCubeList>(map, (c, m) => c.DataCubesReceived?.Invoke(m));
            On<FactoryList>(map, (c, m) => c.FactoriesReceived?.Invoke(m));
            On<LandmarkList>(map, (c, m) => c.LandmarksReceived?.Invoke(m)); // #3494/#3497
            On<PlaceList>(map, (c, m) => c.PlacesReceived?.Invoke(m)); // the lively places
            On<NpcEmote>(map, (c, m) => c.NpcEmoteReceived?.Invoke(m));
            On<GameUnlocks>(map, (c, m) => c.GameUnlocksReceived?.Invoke(m));
            On<MiningProgress>(map, (c, m) => c.MiningProgressReceived?.Invoke(m));
            On<FloraRegrowStarted>(map, (c, m) => c.FloraRegrowStartedReceived?.Invoke(m));
            On<ScanResult>(map, (c, m) => c.ScanResultReceived?.Invoke(m));
            On<WreckRepairStatus>(map, (c, m) => c.WreckRepairStatusChanged?.Invoke(m));
            On<ShipRepairStatus>(map, (c, m) => c.ShipRepairStatusChanged?.Invoke(m));
            On<TradeUpdate>(map, (c, m) => c.TradeUpdated?.Invoke(m));
            On<TradeClosed>(map, (c, m) => c.TradeClosedReceived?.Invoke(m));
            On<NpcGreeting>(map, (c, m) => c.NpcGreetingReceived?.Invoke(m));
            On<ShipAiLine>(map, (c, m) => c.ShipAiLineReceived?.Invoke(m));
            On<VegaJournal>(map, (c, m) => c.VegaJournalReceived?.Invoke(m));
            On<OreScanResult>(map, (c, m) => c.OreScanReceived?.Invoke(m));
            On<PlanetScanResult>(map, (c, m) => c.PlanetScanReceived?.Invoke(m));
            On<WeatherForecast>(map, (c, m) => c.WeatherForecastReceived?.Invoke(m));
            On<DiscoveryLog>(map, (c, m) => c.DiscoveryLogReceived?.Invoke(m));
            On<EnemyLog>(map, (c, m) => c.EnemyLogReceived?.Invoke(m));
            On<PlayerEmote>(map, (c, m) => c.PlayerEmoteReceived?.Invoke(m)); // the feel pass
            On<PlaytestWatchAck>(map, (c, m) => c.PlaytestWatchAckReceived?.Invoke(m)); // the Test Pilot page
            On<PlaytestEvent>(map, (c, m) => c.PlaytestEventReceived?.Invoke(m));
            On<SpaceHeavyShot>(map, (c, m) => c.SpaceHeavyShotReceived?.Invoke(m)); // #3756
            On<BossStatus>(map, (c, m) => c.BossStatusReceived?.Invoke(m)); // #3901: the generic boss bar
            On<OtherSideState>(map, (c, m) => c.OtherSideStateReceived?.Invoke(m)); // #3904: over there or not
            On<OtherSideGates>(map, (c, m) => c.OtherSideGatesReceived?.Invoke(m)); // #3906: the gates' lights
            On<PvpTargets>(map, (c, m) => c.PvpTargetsReceived?.Invoke(m));
            On<DuelNotice>(map, (c, m) => c.DuelNoticeReceived?.Invoke(m));
            On<AchievementList>(map, (c, m) => c.AchievementsReceived?.Invoke(m));
            On<AchievementUnlocked>(map, (c, m) => c.AchievementUnlockedReceived?.Invoke(m));
            On<AchievementRewardDeferred>(map, (c, m) => c.AchievementRewardDeferredReceived?.Invoke(m));
            On<AllianceList>(map, (c, m) => c.AllianceListReceived?.Invoke(m));
            On<AllianceRequestNotice>(map, (c, m) => c.AllianceRequestReceived?.Invoke(m));
            On<TameProgress>(map, (c, m) => c.TameProgressReceived?.Invoke(m));
            On<TameResult>(map, (c, m) => c.TameResultReceived?.Invoke(m));
            On<CompanionList>(map, (c, m) => c.CompanionsReceived?.Invoke(m));
            On<SpeederList>(map, (c, m) => c.SpeedersReceived?.Invoke(m));
            On<SpeederFx>(map, (c, m) => c.SpeederFxReceived?.Invoke(m));
            On<VehicleDesignList>(map, (c, m) => c.VehicleDesignsReceived?.Invoke(m)); // #4260
            On<RailList>(map, (c, m) => c.RailsReceived?.Invoke(m)); // #2113
            On<TrainList>(map, (c, m) => c.TrainsReceived?.Invoke(m)); // #2113
            On<GuardianTrainStatus>(map, (c, m) => c.GuardianTrainStatusReceived?.Invoke(m)); // #4507
            On<LightSwitchLamps>(map, (c, m) => c.LightSwitchLampsReceived?.Invoke(m)); // #4587
            On<CrewList>(map, (c, m) => c.CrewListReceived?.Invoke(m));
            On<CrewInviteNotice>(map, (c, m) => c.CrewInviteReceived?.Invoke(m));
            On<MarkerList>(map, (c, m) => c.MarkerListReceived?.Invoke(m));
            On<NoteList>(map, (c, m) => c.NoteListReceived?.Invoke(m));
            On<StoryStateMessage>(map, (c, m) => c.StoryStateReceived?.Invoke(m));
            On<NetFragmentList>(map, (c, m) => c.NetFragmentsReceived?.Invoke(m));
            On<NetFragmentRevealed>(map, (c, m) => c.NetFragmentRevealedReceived?.Invoke(m));
            On<PlayerMemoryRevealed>(map, (c, m) => c.PlayerMemoryReceived?.Invoke(m));
            On<LoreTextRevealed>(map, (c, m) => c.LoreTextRevealedReceived?.Invoke(m));
            On<ExploredMapData>(map, (c, m) => c.ExploredMapReceived?.Invoke(m));
            On<BuildCodeResult>(map, (c, m) => c.BuildCodeReceived?.Invoke(m));
            On<BuildPasteResult>(map, (c, m) => c.BuildPasteResultReceived?.Invoke(m));
            On<NpcStandingList>(map, (c, m) => c.NpcStandingsReceived?.Invoke(m));
            On<KnownNpcList>(map, (c, m) => c.KnownNpcsReceived?.Invoke(m));
            On<BaseResidentList>(map, (c, m) => c.BaseResidentsReceived?.Invoke(m));
            On<YieldStatus>(map, (c, m) => c.YieldStatusReceived?.Invoke(m)); // #2999
            On<GuardianSystemRevealed>(map, (c, m) => c.GuardianSystemRevealedReceived?.Invoke(m));
            On<CoreHackProgress>(map, (c, m) => c.CoreHackProgressReceived?.Invoke(m));
            On<CoreDialogueMessage>(map, (c, m) => c.CoreDialogueReceived?.Invoke(m));
            On<StoryResolved>(map, (c, m) => c.StoryResolvedReceived?.Invoke(m));
            On<CutscenePlay>(map, (c, m) => c.CutscenePlayReceived?.Invoke(m));
            On<ObjectiveList>(map, (c, m) => c.ObjectiveListReceived?.Invoke(m));
            On<StoryPackStates>(map, (c, m) => c.StoryPackStatesReceived?.Invoke(m));
            On<GuidedPathState>(map, (c, m) => c.GuidedPathStateReceived?.Invoke(m));
            On<ShipNeighbour>(map, (c, m) => c.ShipNeighbourReceived?.Invoke(m)); // #4897
            On<RelayNetworkState>(map, (c, m) => c.RelayNetworkReceived?.Invoke(m));
            On<NpcDialogState>(map, (c, m) => c.NpcDialogReceived?.Invoke(m));
            On<BanditDemand>(map, (c, m) => c.BanditDemandReceived?.Invoke(m));
            On<BanditEncounterResult>(map, (c, m) => c.BanditResultReceived?.Invoke(m));
            On<AdminRoster>(map, (c, m) => c.HandleAdminRoster(m)); // #3505 the admin view's Players tab
            On<AdminEventBacklog>(map, (c, m) => c.HandleAdminEventBacklog(m)); // #3506 the Log tab
            On<AdminEvent>(map, (c, m) => c.HandleAdminEvent(m)); // #3506
            On<DirectChatMessage>(map, (c, m) => c.HandleDirectChat(m)); // #3507
            On<AdminReportList>(map, (c, m) => c.HandleAdminReports(m)); // #3508 the Reports tab
            On<PosterList>(map, (c, m) => c.PosterListReceived?.Invoke(m)); // #4143 photo posters
            On<PosterAdded>(map, (c, m) => c.PosterAddedReceived?.Invoke(m));
            On<PosterRemoved>(map, (c, m) => c.PosterRemovedReceived?.Invoke(m));
            AddAirFlightHandlers(map); // #4790 flying over planets
            return map;
        }

        private void HandleJoinAccepted(JoinAccepted m)
        {
            string ours = EffectiveContentFingerprint;
            if (ours.Length == 0 || !string.Equals(m.ContentFingerprint, ours, StringComparison.Ordinal))
            {
                RefuseMismatchedServer(); // #2222: missing or different — never draw a world with the wrong palette
                return;
            }

            _joined = true;
            TraderDiscountPercent = 0; // #3292: a fresh session starts without one — the server pushes it when there is one
            TraderDiscountFrom = string.Empty;
            ResetCalendarState(); // #3315: the server sends the calendars and unlocks of this world after the join
            DoorLocks.Reset(); // #4620: … and names its locks again
            ResetStoryPackState(); // #3350: the hidden blueprints this player may see come after the join
            ResetAdminState(m.PlayerId, m.AdminCallSupported); // #3502: the role and the admin view come with the session's first player state
            var early = _worldOrder.Announce(m.WorldId);
            ResyncHotbarSlot(); // #2525: the server restored the slot saved at the quit; the hand on screen wins
            JoinAccepted?.Invoke(m);
            DeliverEarlyGround(early);
            ReplayHeldBeforeJoin();
        }

        private void HandleTraderDiscount(TraderDiscountInfo m)
        {
            TraderDiscountPercent = Math.Max(0, Math.Min(100, m.Percent));
            TraderDiscountFrom = m.FromName ?? string.Empty;
            TraderDiscountReceived?.Invoke(m);
        }

        private void HandleWorldReset(WorldReset m)
        {
            var early = _worldOrder.Announce(m.WorldId);
            ResyncHotbarSlot(); // #2525: a world change may load another saved slot — keep the one on screen
            DoorLocks.ForgetDoors(); // #4620: the new world sends its own doors
            WorldResetReceived?.Invoke(m);
            DeliverEarlyGround(early); // #4670: after every handler set the new world up
        }

        // ---------------- Test seams ----------------

        /// <summary>Every server message type with a handler, so a test can pin that no message lost its event when the
        /// switch became a registry. Public because Client.Core has no InternalsVisibleTo (like
        /// <see cref="MaxDispatchPerPoll"/>).</summary>
        public static IEnumerable<Type> HandledMessageTypesForTest => MessageHandlers.Keys;
    }
}
