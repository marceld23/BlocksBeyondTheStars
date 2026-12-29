// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The intent filters <c>Dispatch</c> applies before any handler runs, for the states in which a player
/// may still talk to the server but must not act in the world: the held pause (#995), the body that waits for the
/// respawn choice (#3370) and the pilot who flies over a planet (#4790). The observer filter lives with observer mode (GameServerObserver.cs).
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Messages still served while the world is held paused (#995): the resume path itself, the pause
    /// menu's own "Back to my ship" (#2286), chat and voice (players coordinating the resume), diagnostics,
    /// explicit saves, harmless UI state, read-only requests and admin commands. Everything else — movement,
    /// mining, building, crafting, combat, trading — would mutate a world whose simulation (threats, hunger,
    /// clock) is frozen.</summary>
    private static bool PausedMayHandle(object message) => message switch
    {
        PauseIntent or ChatIntent or VoiceFrame or BumpReport or SaveGameIntent
            or SelectHotbarIntent or AdminCommandIntent => true,
        // #2286: sent FROM the pause menu — in singleplayer that menu is exactly what holds the world, so the
        // intent would never get through otherwise. Every gate (on foot, own ship here, no fight, not falling,
        // cooldown) is still checked in ReturnToShipRefusal; the snap itself moves nothing but the player.
        ReturnToShipIntent => true,
        RequestStarMap or RequestMissions or RequestCompanionsIntent
            or RequestAllianceListIntent or RequestLandingPadsIntent or FarTerrainTileRequest
            or RequestBaseResidentsIntent => true, // reads (#1821: the far view keeps filling in; #2717: the core's resident list)
        // The crew/marker envelopes (#1216/#1217) carry reads AND writes — only the read passes a pause.
        CrewActionIntent c => c.Kind == "list",
        MarkerActionIntent m => m.Kind == "list",
        YieldIntent y => y.Action == YieldIntent.ActionStatus, // #2999: the core screen reads its yield store (a collect waits)
        // #2462 (B12): preferences, the tutorial and the story — sent from the Settings (which the pause menu opens),
        // the Tab menu's Story tab and admin tools. None moves the frozen world: they change this player's own
        // ledger or re-send state. SetNpcCallsIntent used to be dropped here, so a call preference changed from the
        // pause menu only took effect at the next join.
        SetNpcCallsIntent or SkipOnboardingIntent or RequestStoryResolutionIntent or StorySelectIntent
            or SetPlaceNameIntent => true, // #2952: a private place name only changes the player's own ledger
        SetFestivalPrefsIntent or OpenCalendarDoorIntent => true, // #3021 "My festivals"; #3315 a calendar door (the in-game menu) only fills the opener's own bag
        SetBasePadIntent => true, // #3069: a pad's name and access — its dialog may hold a singleplayer world; it moves nothing
        StoryMinigameResultIntent => true, // #3352: the note-key window holds a singleplayer world; it only writes the player's own ledger
        // #3344: the Companions tab's follow choice (one sent on board leaves the world, one taken along steps out beside its
        // owner) and #3398's "take back" of the robot's gear — the Tab menu may hold a singleplayer world; both change only the
        // sender's own companions and backpack. #3870: so does a sample for a research station's archive (Tab → Samples).
        SetCompanionFollowIntent or TakeCompanionGearIntent or GiveSampleToStationIntent => true,
        // #3346: the melody bar can be open while a scene holds a singleplayer world (the sing duel, an Echo's question).
        // A note only advances the sender's own puzzle; its prompts and time-outs wait for the world to run again.
        MelodyNoteIntent => true,
        // #2466 (synthesis §5.7): the pack controls change only the player's own ledger — "skipPack" is the first tutorial
        // card's "I know the game", shown during a singleplayer hold; #2467 watching a scene again changes nothing; #2470
        // "Start the story now" starts the player's own story track. #2471 (issue: "every action is pause-whitelisted"): the
        // Journal can be reached from the pause menu's settings, so starting, skipping, restarting or replaying a chapter or a
        // step, and the Journal's state request, are served too — their lines and cards wait for the client like any other;
        // the frozen world itself does not move. Each action is validated in HandleStoryPackIntent.
        StoryPackIntent => true,
        // #2467 (synthesis §5.7): the cutscene director confirms a scene while its own singleplayer hold is still on — the
        // receipt only stamps the player's own seen ledger.
        CutsceneSeenIntent => true,
        // #2469 (synthesis §5.7): the tutorial's UI teaching flags come from the pause menu too ("Codex" there, VEGA's
        // continue while the menu holds the world) — a flag only ticks off the sender's own lesson.
        UiTutorialEvent or PlaytestWatchIntent => true, // … and a playtest watch list from the pause menu's Test Pilot page (HandlePlaytestWatch)
        // #2478: the duel dialogue holds a singleplayer world while the core waits for an answer (like any scene that takes
        // the camera) — the answer itself must get through. It moves the duel and, at the last node, the story (the win
        // pacifies the machines); nothing of the frozen simulation ticks with it.
        CoreDialogueChoiceIntent => true,
        // #2616: closing an NPC's dialogue panel (the leave) — Esc closes it while the pause menu opens and holds the world.
        // It only ends the sender's own conversation and lets the NPC go back to its day; a real reply still waits.
        NpcDialogChoiceIntent d => d.ChoiceIndex < 0,
        // #2672: the look — colours, face, body paint, tool looks. They only change the sender's own appearance (saved and
        // relayed, rate-limited by the appearance bucket). A player joining while the host alone holds the world sends them
        // in the same poll as the join, before the next tick lifts the hold — dropping them left the newcomer in the
        // default colours with no face or paint for everyone.
        SetAppearanceIntent or SetFaceIntent or SetBodyPaintIntent or SetToolLookIntent => true,
        _ => LetsGoOfTheBoost(message) || EndsOrCoversADive(message) || AdminViewMayPassAHold(message),
    };

    /// <summary>#4790: the dive into an atmosphere while the pause menu holds the world: giving it up (the menu took the helm) and
    /// "my clouds are closed" (sent a moment before the hold). Both only note something for the next tick.</summary>
    private static bool EndsOrCoversADive(object message) => message is CancelEntryIntent or EntryCoverClosedIntent;

    /// <summary>Letting go of the ship's boost — the client sends it the moment the pause menu takes the helm. Dropped,
    /// the server kept the boost on and burned the charge behind the menu; then the two meters disagreed after the hold.
    /// Only the "off": a roll or a boost asked for behind the hold stays a gameplay intent.</summary>
    private static bool LetsGoOfTheBoost(object message)
        => message is ShipManeuverIntent { Kind: ShipManeuverKinds.Boost, On: false };

    /// <summary>#3502: the admin view is reached from the pause menu (its Admin button, "Call an admin") and its panel may hold
    /// a singleplayer world. Entering or leaving admin mode moves nobody but the admin; the panel, the direct chat, the report
    /// list and a report change no simulated state. (The jump needs the invisible mode, which is observer mode and passes the
    /// hold anyway.)</summary>
    private static bool AdminViewMayPassAHold(object message)
        => message is AdminModeIntent or AdminPanelIntent or DirectChatIntent or AdminReportAction or CallAdminIntent or PlayerReportIntent;

    /// <summary>#3370: what a body waiting for the respawn choice (#462) may still send. It lies dead at the death spot at
    /// 0 HP for up to 30 s; the server used to ignore only its moves and its shots, so it could mine, build, open doors,
    /// eat, loot and craft the whole time — and a stock client sent exactly that, because the death screen left the
    /// on-foot controls live (#3369). Served: the answer itself, the moves (<see cref="HandleMove"/> ignores the pose; they
    /// are the client's keep-alive, #964), the off-switches a dying client sends while it folds its gear (a jetpack flag
    /// left on would read as thrusting after the respawn), leaving a trade, and the control plane the held pause keeps
    /// (chat, the F1 report, saves, reads, settings, the player's own ledger and look). Everything else is dropped
    /// silently — the client hides the affordances under the death screen.</summary>
    private static bool ChoicePendingMayHandle(object message) => message switch
    {
        RespawnChoiceIntent or MoveIntent => true,
        SetJetpackIntent jetpack => !jetpack.Active,
        SetGlidingIntent glide => !glide.Active,
        SetSeatedIntent seat => !seat.Active,
        TradeCancelIntent => true,
        _ => PausedMayHandle(message),
    };

    /// <summary>Exposes the respawn-choice intent filter (#3370) so a test can pin what a dead body may still do.</summary>
    public static bool ChoicePendingMayHandleForTest(object message) => ChoicePendingMayHandle(message);

    /// <summary>#4790: what a pilot flying over a planet may send. The ship is the body, so nothing that needs hands or feet at a
    /// place goes through: the flight itself, the map and journey screens, talking, the player's own ledger, the off-switches of
    /// what was on at lift-off and declining an open invitation. <see cref="MoveIntent"/> is only a sign of life
    /// (<see cref="HandleMove"/> ignores the pose). On top of that the control plane the held pause keeps — except what puts a
    /// companion or an item somewhere. Everything else is answered by <see cref="AirborneAllows"/>.</summary>
    private static bool AirborneMayHandle(object message) => message switch
    {
        MoveIntent or FlightPoseIntent or LandHereIntent or PadApproachIntent or ClimbToOrbitIntent => true,
        TravelIntent or HyperjumpSystemIntent or TransitLaunchDoneIntent => true,
        MarkerActionIntent or NoteActionIntent or CrewActionIntent or RequestKnownNpcsIntent => true,
        RequestAllianceIntent or AllianceResponseIntent or DissolveAllianceIntent => true,
        SetWorldRulesIntent or AdminJumpIntent => true, // the rest of the admin view comes with the pause's list
        UnlockGameIntent or MinigameResultIntent or PublishWorldTextureIntent or RemoveWorldTextureIntent => true,
        SetLampIntent or ReleaseRopeIntent => true,
        SetSeatedIntent seat => !seat.Active,
        SetJetpackIntent jetpack => !jetpack.Active,
        SetGlidingIntent glide => !glide.Active,
        TradeCancelIntent => true,
        TradeRespondIntent trade => !trade.Accept,
        DockResponseIntent dock => !dock.Accept,
        DuelIntent duel => string.Equals(duel.Action, "decline", StringComparison.OrdinalIgnoreCase)
            || string.Equals(duel.Action, "end", StringComparison.OrdinalIgnoreCase),
        EnterAtmosphereIntent or CancelEntryIntent or EntryCoverClosedIntent or AtmosphereApproachIntent => false, // the dive is over
        ReturnToShipIntent or SetCompanionFollowIntent or TakeCompanionGearIntent or GiveSampleToStationIntent or MelodyNoteIntent => false,
        _ => PausedMayHandle(message),
    };

    /// <summary>What a client sends by itself, late, or for a scene it has just left: refused in the air like everything
    /// unlisted, but without the line.</summary>
    private static bool AirborneDropsQuietly(object message) => message switch
    {
        EnterAtmosphereIntent or CancelEntryIntent or EntryCoverClosedIntent or AtmosphereApproachIntent or LiftOffIntent => true,
        // The space scene's own traffic, still on its way when the world below took over.
        ShipMoveIntent or ShipManeuverIntent or FireWeaponIntent or TractorPullIntent or SetEvaIntent
            or EnterSpaceIntent or LeaveSpaceIntent or EnterShipIntent or ExitShipIntent => true,
        // The on-foot scene's: reports, looks and lookups nobody asked for by hand.
        FallDamageIntent or SpeederImpactIntent or NetFragmentFoundIntent or NpcGreetIntent or FxIntent or MelodyNoteIntent
            or LocateStationIntent or MarketQuoteIntent or RespawnChoiceIntent or BeamWeaponIntent => true,
        UseStationIntent station => string.IsNullOrEmpty(station.Station), // the client letting go of a station
        _ => false,
    };

    /// <summary>The gate itself (from <c>Dispatch</c>): true lets the intent of an airborne pilot through to its handler. A
    /// refused one is answered with "Land first.", at most one line every <see cref="LandFirstLineSeconds"/> seconds.</summary>
    private bool AirborneAllows(PlayerSession session, object message)
    {
        if (AirborneMayHandle(message))
        {
            return true;
        }

        if (!AirborneDropsQuietly(message) && _uptime >= session.Throttles.NextLandFirstAt)
        {
            session.Throttles.NextLandFirstAt = _uptime + LandFirstLineSeconds;
            Send(session, new ServerMessage { Text = LandFirstLine });
        }

        return false;
    }

    private const string LandFirstLine = "@srv.flight.land_first";
    private const double LandFirstLineSeconds = 2.0;

    /// <summary>Exposes the airborne intent filter (#4790) so a test can pin it for every intent the server handles.</summary>
    public static bool AirborneMayHandleForTest(object message) => AirborneMayHandle(message);

    /// <summary>Test seam: what is refused in the air without the line.</summary>
    public static bool AirborneDropsQuietlyForTest(object message) => AirborneDropsQuietly(message);

    /// <summary>Test seam: what passes the held pause.</summary>
    public static bool PausedMayHandleForTest(object message) => PausedMayHandle(message);
}
