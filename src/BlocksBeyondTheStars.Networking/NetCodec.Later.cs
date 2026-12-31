// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.Networking;

/// <summary>The message registry, continued: the ids from 307 on, split off the static constructor in
/// <c>NetCodec.cs</c> when the file reached 1000 lines (#3069). Ids stay append-only — a new message takes the next free id
/// here.</summary>
public static partial class NetCodec
{
    private static void RegisterLaterMessages()
    {
        // #2972 on-foot PvP: who may be hit, and duels. No protocol bump — an older peer drops them (PvP stays off for it).
        Register(307, typeof(PvpTargets));                   // Server -> Client
        Register(308, typeof(DuelIntent));                   // Client -> Server
        Register(309, typeof(DuelNotice));                   // Server -> Client

        // #2994/#2995 teleporter destinations (bases, pads, beacons, markers, coordinates) and #2999 the base/station yield.
        // No protocol bump — an older peer drops them.
        Register(310, typeof(TeleportToPointIntent));        // Client -> Server
        Register(311, typeof(YieldIntent));                  // Client -> Server
        Register(312, typeof(YieldStatus));                  // Server -> Client
        Register(313, typeof(SetFestivalPrefsIntent));       // Client -> Server (#3021 "My festivals"; an older server drops it)
        Register(314, typeof(SetBasePadIntent));             // Client -> Server (#3069 base landing pads: name + access)

        // #3099 the storage bag screen. No protocol bump — an older server drops the intents (the bag stays shut), an older
        // client the contents.
        Register(315, typeof(OpenBagIntent));                // Client -> Server
        Register(316, typeof(MoveBagItemIntent));            // Client -> Server
        Register(317, typeof(BagContents));                  // Server -> Client

        // #3245 distant fauna: the species of the world just entered, once per world entry. No protocol bump — an older
        // client drops the unknown tag and simply hears no distant calls.
        Register(318, typeof(FaunaRoster));                  // Server -> Client

        // #3292 the flower set's trader discount, pushed when it changes. No protocol bump — an older client drops the tag
        // and shows the full price.
        Register(319, typeof(TraderDiscountInfo));           // Server -> Client

        // #3315 festival day calendars (the Advent calendar) and the cosmetics their doors unlock. No protocol bump — an
        // older server drops the intent, an older client the state (it simply shows no calendar).
        Register(320, typeof(OpenCalendarDoorIntent));       // Client -> Server
        Register(321, typeof(FestivalCalendarState));        // Server -> Client
        Register(322, typeof(CosmeticUnlocks));              // Server -> Client

        // The Sounders story pack (#3368). No protocol bump — an older server drops the intents, an older client the rest.
        Register(323, typeof(UseBlockIntent));               // Client -> Server (#3345 rune stones, puzzle pillars, the Song Spindle)
        Register(324, typeof(NoteSequence));                 // Server -> Client (#3345 a melody at a place)
        Register(325, typeof(MelodyNoteIntent));             // Client -> Server (#3346 a tone of the melody bar, or -1: leave)
        Register(326, typeof(MelodyPuzzleState));            // Server -> Client (#3346 the melody bar: open, progress, prompt, result)
        Register(327, typeof(SetCompanionFollowIntent));     // Client -> Server (#3344 who follows, who stays home or on board)
        Register(328, typeof(BlueprintVisibility));          // Server -> Client (#3350 the hidden blueprints this player may see)
        Register(330, typeof(StoryMinigameStart));           // Server -> Client (#3352 the note-key minigame for a Song Disc)
        Register(331, typeof(StoryMinigameResultIntent));    // Client -> Server (#3352 its answers, or a skip)

        // #3394 the talking robot: E at the own robot companion. No protocol bump — an older server drops it (the robot stays
        // silent); the answer is an ordinary ShipAiLine with the additive SpeakerName.
        Register(332, typeof(TalkToCompanionIntent));        // Client -> Server

        // #3398/#3399 the robot's gear: a weapon and a jetpack given with E, taken back in the Companions tab. No protocol bump —
        // an older server drops the intents (the item stays with the player); the state rides on additive fields.
        Register(333, typeof(GiveCompanionGearIntent));      // Client -> Server
        Register(334, typeof(TakeCompanionGearIntent));      // Client -> Server

        // #3494/#3497 the landmarks: the far silhouettes and the sound emitters of the current world. No protocol bump — an
        // older client drops it (no silhouette, no emitter sound); the blocks stream as chunks either way.
        Register(335, typeof(LandmarkList));                 // Server -> Client

        RegisterAdminViewMessages();
    }

    /// <summary>Flying over a planet (#4790, ids 386 to 399 and 403): dive, lift-off, the pose, landing and climb. No protocol bump:
    /// the client sends them only when the server said that it knows them (<see cref="JoinAccepted.AtmosphereFlightSupported"/>), the
    /// server only to a client with the word <see cref="ClientFeatures.AtmosphereFlight1"/>.</summary>
    private static void RegisterAtmosphereFlightMessages()
    {
        Register(386, typeof(EnterAtmosphereIntent));       // Client -> Server
        Register(387, typeof(CancelEntryIntent));           // Client -> Server
        Register(388, typeof(LiftOffIntent));               // Client -> Server
        Register(389, typeof(FlightPoseIntent));            // Client -> Server (unreliable)
        Register(390, typeof(LandHereIntent));              // Client -> Server
        Register(391, typeof(PadApproachIntent));           // Client -> Server
        Register(392, typeof(ClimbToOrbitIntent));          // Client -> Server
        Register(393, typeof(AtmosphereEntryState));        // Server -> Client
        Register(394, typeof(AirborneState));               // Server -> Client
        Register(395, typeof(FlyingShips));                 // Server -> Client
        Register(396, typeof(LandingSpotState));            // Server -> Client
        Register(397, typeof(LandingGuide));                // Server -> Client
        Register(398, typeof(PadReservation));              // Server -> Client
        Register(399, typeof(SeenFromAirData));             // Server -> Client
        Register(403, typeof(EntryCoverClosedIntent));      // Client -> Server
    }

    /// <summary>Preparing the world of a body ahead of time (#4789, ids 400 to 402). No protocol bump: they go with the messages of
    /// <see cref="RegisterAtmosphereFlightMessages"/>. The next message after these takes 405.</summary>
    private static void RegisterWorldPrepareMessages()
    {
        Register(400, typeof(AtmosphereApproachIntent));    // Client -> Server
        Register(401, typeof(BodyLandInfo));                // Server -> Client
        Register(402, typeof(WorldLoadProgress));           // Server -> Client
    }

    /// <summary>The guided path (#4869, id 404) — no protocol bump: it goes only to a client with the word
    /// <see cref="ClientFeatures.Path1"/> — and what came after it.</summary>
    private static void RegisterGuidedPathMessages()
    {
        Register(404, typeof(GuidedPathState));              // Server -> Client

        // #4897: the ship beside the own floating one. No protocol bump — an older client drops it.
        Register(405, typeof(ShipNeighbour));                // Server -> Client
    }

    /// <summary>#3502 the in-game admin view (ids 336–347): admin mode, the roster, the event log, the direct chat and the world's
    /// reports. No protocol bump — an older server drops the intents (no admin view), an older client the state. The next
    /// message after these takes 348.</summary>
    private static void RegisterAdminViewMessages()
    {
        Register(336, typeof(AdminModeIntent));              // Client -> Server (#3503 enter / leave admin mode)
        Register(337, typeof(AdminPanelIntent));             // Client -> Server (#3505/#3506 the panel opened / closed)
        Register(338, typeof(AdminRoster));                  // Server -> Client (#3505 every online player, 1 Hz)
        Register(339, typeof(AdminJumpIntent));              // Client -> Server (#3505 jump to a player or a place)
        Register(340, typeof(AdminEventBacklog));            // Server -> Client (#3506 the log when the panel opens)
        Register(341, typeof(AdminEvent));                   // Server -> Client (#3506 one live event)
        Register(342, typeof(DirectChatIntent));             // Client -> Server (#3507 a direct line)
        Register(343, typeof(DirectChatMessage));            // Server -> Client (#3507)
        Register(344, typeof(AdminReportList));              // Server -> Client (#3508 the world's reports)
        Register(345, typeof(AdminReportAction));            // Client -> Server (#3508 done / open again)
        Register(346, typeof(CallAdminIntent));              // Client -> Server (#3508 "Call an admin")
        Register(347, typeof(PlayerReportIntent));           // Client -> Server (#3508 a player report, also the portal mirror)
        Register(348, typeof(GuardianGiantStatus));          // Server -> Client (#3676 a guardian giant fight: move, aim, boss bar)

        // The feel pass: a player's emotes and the body states other players see (a flinch, the fall, the rise). No
        // protocol bump — an older server drops the intent (the emote shows on the sender only), an older client the
        // broadcast. The next message after these takes 351.
        Register(349, typeof(PlayerEmoteIntent));            // Client -> Server
        Register(350, typeof(PlayerEmote));                  // Server -> Client

        // #3753/#3754/#3756 space combat that moves: the barrel roll and the boost, and a hostile's heavy shot. No
        // protocol bump — an older server drops the intent (the roll is a picture only, the boost is not checked), an
        // older client drops the heavy shot (it still takes the damage). The next message after these takes 353.
        Register(351, typeof(ShipManeuverIntent));           // Client -> Server
        Register(352, typeof(SpaceHeavyShot));               // Server -> Client

        // #3766 a block carried over the head and thrown. No protocol bump — an older server drops both intents (the
        // block is never lifted), and the flight reaches an older client as a WorldFx kind it ignores. The next
        // message after these takes 355.
        Register(353, typeof(CarryBlockIntent));             // Client -> Server
        Register(354, typeof(ThrowBlockIntent));             // Client -> Server

        // The Test Pilot page: a playtest task's steps the game can recognise. The client names the game events its task
        // waits for, the server reports the ones the sender causes. No protocol bump — an older server drops the intent
        // (no ack comes, the player ticks those steps off by hand), an older client never asks. The next message after
        // these takes 358.
        Register(355, typeof(PlaytestWatchIntent));          // Client -> Server
        Register(356, typeof(PlaytestWatchAck));             // Server -> Client
        Register(357, typeof(PlaytestEvent));                // Server -> Client

        // The lively places: the inhabited places of the current world (bounds, colour, door signs, effect points, market
        // day) and an NPC's gesture without a line. No protocol bump — an older client drops both (no place greeting, no
        // signs, no place sound; the gesture is simply not played).
        Register(358, typeof(PlaceList));                    // Server -> Client
        Register(359, typeof(NpcEmote));                     // Server -> Client

        // #3870: a sample handed to a research station's archive. An older server drops it (the client offers the button
        // only aboard a research station, which an older server never makes). The next message after this takes 361.
        Register(360, typeof(GiveSampleToStationIntent));    // Client -> Server

        RegisterSkyLightsMessages();
        RegisterPosterMessages();
    }

    /// <summary>The package "photo posters" (epic #4138, ids 365 and up). Extended ids, so none of them needs a protocol
    /// bump of its own: an older client drops the lists (it shows no posters) and an older server drops the intents (the
    /// client offers hanging only when the server's rules name the poster rule).</summary>
    private static void RegisterPosterMessages()
    {
        Register(365, typeof(PlacePosterIntent));           // Client -> Server
        Register(366, typeof(RemovePosterIntent));          // Client -> Server
        Register(367, typeof(PosterList));                  // Server -> Client
        Register(368, typeof(PosterAdded));                 // Server -> Client
        Register(369, typeof(PosterRemoved));               // Server -> Client — the next message after this takes 370
    }

    /// <summary>The package "sky-lights &amp; other side" (epic #3891, ids 361 and up): its messages in the order they were
    /// taken. A method of its own so that <see cref="RegisterAdminViewMessages"/> stays under the code-health limit.</summary>
    private static void RegisterSkyLightsMessages()
    {
        RegisterGuidedPathMessages();

        // #3901 the generic boss bar: a boss fight's name, health, shield and phase (the escort cruiser, #3900). No protocol
        // bump — an older client drops it (no bar; the fight itself is ordinary space state). The next message after
        // this takes 362.
        Register(361, typeof(BossStatus));                  // Server -> Client

        // #3904 the other side: where the player stands (over there or not), the entry gate's marker and the sound-block
        // meter. No protocol bump — an older client drops it, and it can never cross (capability word otherside1). The
        // next message after this takes 363.
        Register(362, typeof(OtherSideState));              // Server -> Client

        // #3898 the held beam of a weapon (the Guardian laser): one tick per message while the fire control is held. No
        // protocol bump — an older server drops it (the weapon then only fires its tap shot). What the others see rides
        // on ActionFx (two new kinds an older client ignores). The next message after this takes 364.
        Register(363, typeof(BeamWeaponIntent));            // Client -> Server

        // #3906 the rune gates around a player who is over there, for the tall lights the client stands over them. No
        // protocol bump — an older client drops it (and can never cross). The next message after this takes 365.
        Register(364, typeof(OtherSideGates));              // Server -> Client

        RegisterIncidentMessages();
        RegisterMarketMessages();
        RegisterSignMessages();
        RegisterVehicleDesignMessages();
        RegisterGuardianSpeederMessages();
        RegisterGuardianTrainMessages();
        RegisterLightSwitchMessages();
        RegisterPinboardMessages();
        RegisterDoorKeyMessages();
        RegisterAtmosphereFlightMessages();
        RegisterWorldPrepareMessages();
    }

    /// <summary>Door keys (#4620, ids 384 and 385): linking a blank key, and the names of the locks. What a door says about
    /// its lock rides the door list (<c>DoorList.Locks</c>, additive). No protocol bump: an older server drops the intent, an
    /// older client drops the names and is refused at a locked door like at one a crystal signal locks.</summary>
    private static void RegisterDoorKeyMessages()
    {
        Register(384, typeof(LinkDoorKeyIntent));           // Client -> Server
        Register(385, typeof(DoorLockNames));               // Server -> Client
    }

    /// <summary>Pinboards (#4585, id 383): one change to a board's notes. The boards themselves travel in the poster lists (a
    /// <c>NetPoster</c> of kind 4). No protocol bump: an older server drops the intent and has no pinboards to change.</summary>
    private static void RegisterPinboardMessages()
    {
        Register(383, typeof(EditPinboardIntent));          // Client -> Server
    }

    /// <summary>The Guardian speeder (#4504, id 379): the armed vehicle's trigger. The shot itself rides the sentry tracer
    /// (<c>SentryShot</c> with a colour). No protocol bump: an older server drops the intent (the laser then does nothing).</summary>
    private static void RegisterGuardianSpeederMessages()
    {
        Register(379, typeof(VehicleFireIntent));           // Client -> Server
    }

    /// <summary>The Guardian train (#4507, id 380): its phase and the blackout of a turn while chased. The train itself rides
    /// the train list (<c>NetTrain.Kind</c>/<c>Chasers</c>, additive). No protocol bump: an older client drops it.</summary>
    private static void RegisterGuardianTrainMessages()
    {
        Register(380, typeof(GuardianTrainStatus));         // Server -> Client
    }

    /// <summary>The light switch (#4587, ids 381 and 382): working a switch and the list of lamps around it. No protocol bump:
    /// an older server drops the intent (the switch then does nothing), an older client drops the list.</summary>
    private static void RegisterLightSwitchMessages()
    {
        Register(381, typeof(LightSwitchIntent));           // Client -> Server
        Register(382, typeof(LightSwitchLamps));            // Server -> Client
    }

    /// <summary>The package "random mini events" (epic #4169, ids 370 and up): its messages in the order they were taken.</summary>
    private static void RegisterIncidentMessages()
    {
        // #4152 an incident's client-side effect (the drive is down, a night of shooting stars). No protocol bump — an
        // older client drops it and the incident runs without the effect. The next message after this takes 371.
        Register(370, typeof(IncidentState));               // Server -> Client
    }

    /// <summary>The package "credits" (epic #4243, ids 371 and up): its messages in the order they were taken. Protocol v14 —
    /// a client without them would face empty counters, because nothing is bartered through recipes any more.</summary>
    private static void RegisterMarketMessages()
    {
        // #4231/#4232 the credit market: ask for a counter's quote, buy or sell at it, and the two answers.
        Register(371, typeof(MarketQuoteIntent));           // Client -> Server
        Register(372, typeof(MarketTradeIntent));           // Client -> Server
        Register(373, typeof(MarketQuote));                 // Server -> Client
        Register(374, typeof(MarketTradeResult));           // Server -> Client

        // #4237 credits in the player-to-player trade window. The next message after this takes 376.
        Register(375, typeof(TradeCreditsIntent));          // Client -> Server
    }

    /// <summary>The package "signs" (#4249, ids 376 and up). Signs travel in the poster lists (a <c>NetPoster</c> of kind 1),
    /// so only the edit is new. No protocol bump: an older server drops it, and the client offers signs only when the
    /// server's rules name the sign rule.</summary>
    private static void RegisterSignMessages()
    {
        // #4249 a sign's new text.
        Register(376, typeof(EditSignIntent));              // Client -> Server
    }

    /// <summary>The package "vehicle workshop" (#4260, ids 377 and up): a player's own speeder or boat design, built from
    /// blocks. The design itself rides the vehicle list (<c>NetSpeeder.Design</c>, additive). No protocol bump: an older
    /// server drops the intent, an older client drops the list and draws the standard vehicles.</summary>
    private static void RegisterVehicleDesignMessages()
    {
        // #4260 build / reset the own design, and the player's own designs. The next message after this takes 379.
        Register(377, typeof(BuildVehicleDesignIntent));    // Client -> Server
        Register(378, typeof(VehicleDesignList));           // Server -> Client
    }
}
