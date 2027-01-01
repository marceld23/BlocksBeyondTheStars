// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>Where a player's ship has its place, as the save writes it: an old pad (<paramref name="Index"/>, else -1), a base pad
/// (<paramref name="BasePad"/>, else empty) or a free spot (<paramref name="FreeSpot"/>, else empty) — at most one of the
/// three.</summary>
public readonly record struct PadClaim(int Index, string BasePad, string FreeSpot);

/// <summary>Per-connection server-side player session bookkeeping.</summary>
public sealed class PlayerSession
{
    public int ConnectionId { get; }
    public PlayerState State { get; }

    /// <summary>True once the player has completed the join handshake.</summary>
    public bool Joined { get; set; }

    /// <summary>Armed whenever the server authoritatively places this player on a surface (join, travel
    /// landing, respawn). While armed, position reports far away from the placed position are dropped —
    /// the client keeps streaming its pre-snap pose (the scene-default transform near the world origin,
    /// or the pre-respawn spot) until it processes the snap, and trusting those reports overwrote the
    /// fresh spawn and entombed new players in the origin column (#865, the root cause of #834).
    /// Cleared by the first report that lands near the authoritative position.</summary>
    public bool AwaitingSpawnAdopt { get; set; }

    /// <summary>#2723: the uptime until which this player has just been put into a ship interior (their own, or a docked
    /// friend's). Every ship interior shares the same coordinates, so a pose the client sends from the interior it is
    /// leaving lies right beside the new heal tank and passes the spawn gate above; until this time a report from
    /// outside the hull is taken as such a stale pose and dropped (the client stands at the heal tank).</summary>
    public double ShipInteriorSettleUntil { get; set; }

    /// <summary>#2001: the uptime of the last accepted move and the ground covered since the last step pulse — a
    /// walking (not sneaking) player shakes the sand every few blocks.</summary>
    public double StepClockAt { get; set; }
    public float StepDistance { get; set; }

    /// <summary>The player's UI language ("en"/"de") sent on join (item 15). Server-authored dynamic text — LLM
    /// NPC greetings — is generated in this language. Connection-scoped (not persisted); defaults to English.</summary>
    public string Locale { get; set; } = "en";

    /// <summary>The celestial-body id of the world this player is currently in. With multi-world, each
    /// player can be on a different body; the server sets <c>_worlds.Active</c> to this before handling the
    /// player's messages / streaming their chunks. Empty until the join places them. Mirrors
    /// <see cref="State"/>.<c>CurrentLocationId</c> so it is persisted (restored to the last body on load).</summary>
    public string CurrentLocationId
    {
        get => State.CurrentLocationId;
        set => State.CurrentLocationId = value;
    }

    /// <summary>The world id (#1534) this client was last told is current — by <c>JoinAccepted</c> or a
    /// <c>WorldReset</c>. The client drops every chunk stamped with another world's id, so a landing that
    /// skips the reset may only happen while this still names the body being landed on (#2117).</summary>
    public int AnnouncedWorldId { get; set; }

    /// <summary>The fixed landing pad this player currently holds on their body (item 38), or -1 if none. Pads
    /// are communal + occupancy is live: a pad counts as taken only while its holder is on the body (not in
    /// space). Set when landing; superseded on the next landing; ignored once the player is in space/elsewhere.
    /// Mirrors <see cref="State"/>.<c>LandingPadIndex</c> so it is persisted (#848) — the pad is where the ship
    /// is parked, so a reload that forgot it left the ship on the far side of the planet.</summary>
    public int AssignedPadIndex
    {
        get => State.LandingPadIndex;
        set => State.LandingPadIndex = value;
    }

    /// <summary>#3069: the player-built base pad this player holds on their body (its cell), or null — then
    /// <see cref="AssignedPadIndex"/> names a communal pad. Mirrors <see cref="State"/>.<c>LandingBasePad</c> ("x,y,z") so
    /// it is persisted like the index.</summary>
    public Vector3i? AssignedBasePad
    {
        get => ParseCell(State.LandingBasePad);
        set => State.LandingBasePad = value is { } c ? CellText(c) : string.Empty;
    }

    /// <summary>#4795: the free spot this player's ship stands on (or is kept for, while they are up), or null. Mirrors
    /// <see cref="State"/>.<c>LandingFreeSpot</c>.</summary>
    public FreeLandingSpot? AssignedFreeSpot => FreeLandingSpot.Parse(State.LandingFreeSpot);

    /// <summary>The place of the ship as one value (#4795): keep it before a try and put it back when the try is refused. The server
    /// changes the place only through this and the <c>Hold…</c> methods, so the three kinds never stand side by side.</summary>
    public PadClaim Claim
    {
        get => new(State.LandingPadIndex, State.LandingBasePad, State.LandingFreeSpot);
        set
        {
            State.LandingPadIndex = value.Index;
            State.LandingBasePad = value.BasePad;
            State.LandingFreeSpot = value.FreeSpot;
        }
    }

    public void HoldNoPad() => Claim = new PadClaim(-1, string.Empty, string.Empty);

    public void HoldPad(int index) => Claim = new PadClaim(index, string.Empty, string.Empty);

    public void HoldBasePad(Vector3i cell) => Claim = new PadClaim(-1, CellText(cell), string.Empty);

    public void HoldFreeSpot(FreeLandingSpot spot) => Claim = new PadClaim(-1, string.Empty, spot.ToString());

    private static string CellText(Vector3i c) => System.FormattableString.Invariant($"{c.X},{c.Y},{c.Z}");

    private static Vector3i? ParseCell(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        var parts = text!.Split(',');
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        return parts.Length == 3
               && int.TryParse(parts[0], System.Globalization.NumberStyles.Integer, inv, out int x)
               && int.TryParse(parts[1], System.Globalization.NumberStyles.Integer, inv, out int y)
               && int.TryParse(parts[2], System.Globalization.NumberStyles.Integer, inv, out int z)
            ? new Vector3i(x, y, z)
            : null;
    }

    /// <summary>#3245: the species table whose <c>FaunaRoster</c> this client was last sent (the world's roster array, compared
    /// by reference), or null — then the next environment send carries the roster again. Cleared by every
    /// <c>WorldReset</c>, so each world entry tells the client its world's animals once.</summary>
    public Shared.Definitions.CreatureSpecies[]? FaunaRosterSent { get; set; }

    /// <summary>#2436: the storage crate whose crate screen this player has open, or null — the server re-sends that
    /// crate's contents after every change for as long as it is set. Transient; cleared when the screen closes or the
    /// crate is gone.</summary>
    public string? OpenContainerId { get; set; }

    /// <summary>Fleet admin: the operator of this hosting installation, as opposed to the owner of one world
    /// (issue #487). Granted on join from <see cref="Shared.Configuration.ServerConfig.FleetAdminPlayers"/> and
    /// deliberately <b>never persisted</b> — see that property for why a saved role would leak between worlds.
    /// The only gate for the invisible observer mode.</summary>
    public bool IsFleetAdmin { get; set; }

    /// <summary>Observer mode (issue #487): this player is invisible to everyone — no presence, no avatar, no
    /// nameplate — leaves no footprint in the world (no parked ship, no landing pad, no fauna) and is ignored by
    /// creatures. Session-scoped, never persisted: a crash or reconnect always drops back to normal play, which
    /// is the safe default. Set for a fleet admin's <c>/spectate</c> and for the invisible admin mode (#3503), which world
    /// admins may enter too — except on an official hosted world, where only a fleet admin goes invisible.</summary>
    public bool Spectating { get; set; }

    /// <summary>True while the player only watches the world and is no part of it: an admin who observes
    /// (<see cref="Spectating"/>) or a player who has fallen on a Hard Survival world (#3765). The world's proximity
    /// rules ask this — doors, presence sensors, sleeping animals and giants, drops on the ground, the rescue from rock —
    /// so a watcher's flying camera touches nothing. The server follows that camera (it streams the land around it),
    /// which is why the position alone cannot tell.</summary>
    public bool Watching => Spectating || Respawn.Fallen;

    /// <summary>The admin view (#3502): admin mode, its entry point, the open panel and the direct-chat conversations.</summary>
    public PlayerSessionAdmin Admin { get; } = new();

    /// <summary>Chat rate limit, anti-spam windows and report evidence of this connection (#1208, #1222).</summary>
    public PlayerSessionChat Chat { get; } = new();

    /// <summary>The arcade install id this client joined with (glitch.fun guests), or empty. It is the only
    /// identity such a guest has, so a report is worth nothing to an operator without it.</summary>
    public string InstallId { get; set; } = string.Empty;

    /// <summary>Rate limits and token buckets (appearance, effects, voice, paint, pastes, toasts, message flood).</summary>
    public PlayerSessionThrottles Throttles { get; } = new();

    /// <summary>Where the entombment rescue last moved this player during the CURRENT episode of being sealed
    /// in (#1367), or null when they are out in the open. A rescue whose destination is the same blocked spot
    /// as last time is skipped instead of re-teleporting and re-announcing every second.</summary>
    public Shared.Geometry.Vector3f? EntombedRescueSpot { get; set; }

    /// <summary>#3082: achievements that came due while their reward did not fit — told once, then retried whenever this
    /// player's inventory changes (<see cref="RewardRetryDue"/>) and every few seconds, until the reward fits. Empty for
    /// almost everybody, which is what keeps the retry free.</summary>
    public System.Collections.Generic.HashSet<string> DeferredRewards { get; } = new(System.StringComparer.Ordinal);

    /// <summary>#3082: the inventory changed while a reward waits — the next tick tries to hand it over.</summary>
    public bool RewardRetryDue { get; set; }

    /// <summary>#4749: this player's achievement counters moved; the tick sends the list once.</summary>
    public bool AchievementListDue { get; set; }

    /// <summary>#3147: the landing pads (per body, communal "pad:&lt;index&gt;" or base "basepad:&lt;cell&gt;") this admin was told about
    /// building on in this session — the "nobody lands here while it is built over" hint is said once per pad.</summary>
    public System.Collections.Generic.HashSet<string> PadBuildHints { get; } = new(System.StringComparer.Ordinal);

    /// <summary>#3083: seconds until the festival spawner may lay this player's next festival block (counts down by one
    /// spawn pass at a time; 0 = now). Session-only: a rejoin may lay one at once, the persisted budget still holds.</summary>
    public double FestivalSpawnWait { get; set; }

    /// <summary>What was streamed to this client: chunks, the settled view, the look-ahead, far-terrain tiles.</summary>
    public PlayerSessionStreaming Streaming { get; } = new();

    /// <summary>#2960: the arrival burst of wildlife is due for this player (set by the join and by a landing), and how
    /// long it has waited so far for the ground of the spawn ring to stream in. See <c>GameServerFaunaSeed</c>.</summary>
    public bool FaunaSeedDue { get; set; }
    public double FaunaSeedWaited { get; set; }

    /// <summary>The app-level heartbeat and this player's pause-menu hold (#964, #973).</summary>
    public PlayerSessionLiveness Liveness { get; } = new();

    /// <summary>The client's requested render distance in chunks (from its JoinRequest), or 0 if it didn't say.
    /// When set, it drives this player's streaming radius (clamped server-side) instead of the host's config —
    /// so the in-game View Distance slider extends the actually-streamed terrain on dedicated servers too, not
    /// only the local fog. 0 = fall back to <see cref="ServerConfig.ViewDistanceChunks"/>.</summary>
    public int ViewDistance { get; set; }

    /// <summary>Short rolling history of the player's recent state (for /bump diagnostics).</summary>
    public List<BumpSample> History { get; } = new();
    public double SinceHistorySample;

    // --- Per-player ship fleet (P4: one ship per player, no crew) ---
    // Each player owns their own ships and one is active (flown + stamped into their world). The server
    // serves a player by pointing its ship cursor at this fleet. Empty until the join sets it up.

    /// <summary>This player's owned ships, keyed by ship id.</summary>
    public Dictionary<string, ShipState> Ships { get; } = new();

    /// <summary>The id of this player's active ship (the one flown + stamped). Mirrors
    /// <see cref="State"/>.<c>ActiveShipId</c> so a reload hands back the ship they were flying (#848).</summary>
    public string ActiveShipId
    {
        get => State.ActiveShipId;
        set => State.ActiveShipId = value;
    }

    // Avatar colours (packed 0xRRGGBB) relayed to other players. Sensible defaults until set.
    public int SkinColor { get; set; } = 0xD9AE8C;
    public int TorsoColor { get; set; } = 0x3372CC;
    public int ArmColor { get; set; } = 0x3372CC;
    public int LegColor { get; set; } = 0x40404F;

    /// <summary>#3767: the figure's voice as the client sent it with its colours (<c>PlayerVoice.Pack</c>, sanitized); 0 = not
    /// set, the middle voice. Session memory like the colours: the client sends it again at every join.</summary>
    public int Voice { get; set; }

    /// <summary>Ship hull colour (packed 0xRRGGBB), relayed so other players see this player's ship tinted
    /// (item 32). Default = the steel tint the ship hull used before hull colours existed.</summary>
    public int HullColor { get; set; } = 0xD1D6E0;

    // --- Ship AI companion "VEGA" session bookkeeping (persisted progress lives in State.Milestones) ---

    /// <summary>#2460 (B01): the player as they arrived — the newcomer-vs-veteran decision and the story keys
    /// they carried — taken once at the very top of the join, before anything in the join pays knowledge or
    /// blueprints. Session-scoped; see <see cref="JoinSnapshot"/>.</summary>
    public JoinSnapshot Join { get; set; } = JoinSnapshot.Empty;

    /// <summary>#2465: true while the join itself places the player (ship setup, the spawn body counted as visited, a
    /// station re-boarded, a flight resumed). Game events (<c>GameServer.RaiseGameEvent</c>) raise nothing until the
    /// join is through — being put somewhere is not something the player did.</summary>
    public bool InJoinPlacement { get; set; }

    /// <summary>#2465: server uptime of the last <c>insight:companion_ward</c> game event — the ward holds on every enemy
    /// tick, so the event is raised at most once per <c>GameServer.InsightEventCooldownSeconds</c>.</summary>
    public double CompanionWardEventAt { get; set; } = double.NegativeInfinity;

    /// <summary>#2466: the <c>JoinRequest.Features</c> words of this client (<c>packs1</c>, <c>cutscenes1</c>). A local
    /// player (<c>AddLocalPlayer</c>) runs in this build and gets <c>packs1</c>. Session-scoped.</summary>
    public HashSet<string> ClientFeatures { get; } = new(System.StringComparer.Ordinal);

    /// <summary>#3021 "My festivals": the festival keys this player celebrates (the resolved preset, own list and language),
    /// or null until resolved — then the default (the big world festivals + the join locale's) applies. Session-scoped: the
    /// selection is the client's setting, sent at join and on every change.</summary>
    public HashSet<string>? CelebratedFestivals { get; set; }

    /// <summary>#3315: the player's local UTC offset in minutes, clamped to ±14 h — a festival day calendar's doors open at the
    /// player's local midnight. From the join and every door request; session-scoped (0 = UTC for an older client).</summary>
    public int UtcOffsetMinutes { get; set; }

    /// <summary>#3315: what this client was last told of each festival day calendar that showed (by calendar key) — a change
    /// sends the state again; a calendar that ends sends one last inactive state and leaves this map.</summary>
    public Dictionary<string, Shared.Festivals.CalendarDay> CalendarsShown { get; } = new(System.StringComparer.Ordinal);

    /// <summary>#2466: the client understands story packs (<c>packs1</c>); without it the legacy tutorial mode applies
    /// (old keys, server-composed text, no pack chips).</summary>
    public bool SupportsPacks => ClientFeatures.Contains(Networking.Messages.ClientFeatures.Packs1);

    /// <summary>Story-pack, Journal and cutscene pacing (#2466, #2467, #2471, #2475, #2499).</summary>
    public PlayerSessionStory Story { get; } = new();

    /// <summary>#2467: the client plays data-driven cutscenes (<c>cutscenes1</c>); without it a scene counts as seen at
    /// once and the narrator line alone carries it.</summary>
    public bool SupportsCutscenes => ClientFeatures.Contains(Networking.Messages.ClientFeatures.Cutscenes1);

    /// <summary>#2499: the client draws a VEGA line's buttons (<c>choices1</c>, <c>ShipAiLine.Choices</c>); without it the
    /// first-start question is never asked and a course offer is the plain line.</summary>
    public bool SupportsChoices => ClientFeatures.Contains(Networking.Messages.ClientFeatures.Choices1);

    /// <summary>#2616: the client's dialogue panel takes the server's close and sends the leave (<c>dialogclose1</c>);
    /// without it no close is sent (an older panel would pop open again to show it).</summary>
    public bool SupportsDialogClose => ClientFeatures.Contains(Networking.Messages.ClientFeatures.DialogClose1);

    /// <summary>#3405: E at the own robot opens a conversation in the dialogue panel (<c>robottalk1</c>); without it the
    /// robot says one line in VEGA's panel as before.</summary>
    public bool SupportsRobotTalk => ClientFeatures.Contains(Networking.Messages.ClientFeatures.RobotTalk1);

    /// <summary>#3904: the client can show the other side (<c>otherside1</c>); without it the player can never cross — an
    /// older build would draw the other side as the real one.</summary>
    public bool SupportsOtherSide => ClientFeatures.Contains(Networking.Messages.ClientFeatures.OtherSide1);

    /// <summary>#4790: the client can fly over a planet (<c>atmosflight1</c>); without it none of the flight's messages is sent to it
    /// or taken from it.</summary>
    public bool SupportsAtmosphereFlight => ClientFeatures.Contains(Networking.Messages.ClientFeatures.AtmosphereFlight1);

    /// <summary>#4839: the client has the texts of the next goal (<c>goals1</c>); without it the chip stays empty when no
    /// story, training or mission is open, as before.</summary>
    public bool SupportsGoals => ClientFeatures.Contains(Networking.Messages.ClientFeatures.Goals1);

    /// <summary>#4868: the client shows the guided path and has VEGA's projects (<c>path1</c>); without it the player is free
    /// and hears nothing of either.</summary>
    public bool SupportsPath => ClientFeatures.Contains(Networking.Messages.ClientFeatures.Path1);

    /// <summary>#4907 to #4910: the client has the later texts of the objective line (<c>goals2</c>); without it the server sends
    /// the older text (<see cref="NextGoalRules.Known"/>).</summary>
    public bool SupportsGoalSteps => ClientFeatures.Contains(Networking.Messages.ClientFeatures.Goals2);

    /// <summary>#4921, #4922: the client keeps a flight's rocks, builds them from recipes and takes craters whole
    /// (<c>rocks1</c>); without it every rock is in every state and every block is a message.</summary>
    public bool SupportsRocks => ClientFeatures.Contains(Networking.Messages.ClientFeatures.Rocks1);

    /// <summary>#4922: the rocks this client has been told of (only with <see cref="SupportsRocks"/>).</summary>
    internal RocksTold RocksTold { get; } = new();

    /// <summary>#3904: true while the player is on the other side — the same world, in a player state. Session state, false
    /// by default. The other-side core (<c>GameServerOtherSide*.cs</c>) owns it and is the only writer; everybody else only
    /// reads it (what a player may do over there, who sees whom, which chunk variant they get).</summary>
    public bool OtherSide { get; set; }

    /// <summary>#4024: the reason of the last other-side state this player's client was told that was more than a count
    /// (<c>OtherSideReasons</c>: crossed, returned, forced, moved, rejoined, admin); empty until one. Diagnostics only — the
    /// <c>/bump</c> snapshot shows how the player got to the side they are on.</summary>
    public string OtherSideLastChange { get; set; } = string.Empty;

    /// <summary>Tutorial step counters and the moments its courses are offered at (#2469, #2480, #2482).</summary>
    public PlayerSessionTutorial Tutorial { get; } = new();

    /// <summary>#4897: the ship beside the own floating one, as last told to this player.</summary>
    internal ShipNeighbourMemory Neighbour { get; } = new();

    /// <summary>VEGA's pacing: advisor, context tips, chatter, welcome back and praise.</summary>
    public PlayerSessionVega Vega { get; } = new();

    /// <summary>#2082: favourite meals this player has thrown toward the next feed-tame, per herd ("location:species"). Transient,
    /// like the wild animals it counts for.</summary>
    public Dictionary<string, int> FavouriteMeals { get; } = new();

    /// <summary>The suit lamp is switched on (client-reported via <c>SetLampIntent</c>; the server only sees
    /// whether the lamp is CARRIED otherwise). Session-scoped — a rejoin starts with the lamp off, like the client.</summary>
    public bool LampOn { get; set; }

    /// <summary>#3766: the player holds one block of the selected hotbar stack over the head with both hands. A stance
    /// of this connection (not persisted): the block is still in the stack. Shown to the others as the
    /// <c>GearLook.CarryingOverhead</c> bit, and only while the player still can carry (<c>CanCarryBlock</c>).</summary>
    public bool CarryingBlock { get; set; }

    /// <summary>#3766: the uptime the next throw is allowed at.</summary>
    public double NextBlockThrowAt { get; set; }

    /// <summary>Zero-g construction mode on the boarded player-built station (#1842): the suit floats everywhere
    /// on the station, not only beyond its gravity volume. Per player, session-only and deliberately never
    /// persisted — it is cleared on leaving the station, on any world change and on disconnect, so a rejoin
    /// always lands walking. Any boarder of a player station may set it for themselves.</summary>
    public bool StationZeroG { get; set; }

    /// <summary>Server uptime (seconds) at which <see cref="StationZeroG"/> was last switched OFF, or negative
    /// infinity. A fall reported within the grace window after that is not a fall: the player was hovering
    /// in zero-g when the gravity came back, and the drop to the deck is the mode's doing, not theirs.</summary>
    public double StationZeroGOffAt { get; set; } = double.NegativeInfinity;

    /// <summary>NPC radio calls, dialogue rewards, the open conversation, wishes and passing greetings.</summary>
    public PlayerSessionNpc Npc { get; } = new();

    /// <summary>Uptime before which the player's companions do not growl at them again (#1210).</summary>
    public double NextCompanionAlertAt { get; set; }

    /// <summary>The pending deferred death-respawn choice (#462).</summary>
    public PlayerSessionRespawn Respawn { get; } = new();

    /// <summary>The pending automatic landed-ship transit (#1614).</summary>
    public PlayerSessionTransit Transit { get; } = new();

    /// <summary>The flight over a planet (#4790): dive, pose and landing.</summary>
    public PlayerSessionFlight Flight { get; }

    /// <summary>What the planet map from the air still owes this client (#4800).</summary>
    public PlayerSessionAirMap AirMap { get; } = new();

    /// <summary>The random mini events (#4152): this player's roll schedule, per-key cooldowns and last story progress.</summary>
    public PlayerSessionIncidents Incidents { get; } = new();

    /// <summary>The pending bandit hold-up and the ambush and briefing pacing.</summary>
    public PlayerSessionBandit Bandit { get; } = new();

    /// <summary>Hazard scans: heal tank and bed nearby, temperature, exposure, toxic water, Valuma's mood.</summary>
    public PlayerSessionHazards Hazards { get; } = new();

    /// <summary>#2264: server uptime until which a fall does not hurt — a phase block, a trapdoor or a bridge deck opened
    /// under this player (kid rule: a moving block never hurts).</summary>
    public double MovingFallGraceUntil { get; set; }

    /// <summary>#2276: set when the player sinks back below a planet's atmosphere line, cleared at the first landing
    /// (a reported fall is swallowed, or the feet rest on ground for a moment). Full gravity returns at the line, so the
    /// way back down from above it must never end in a fatal fall — the suit brakes the descent.</summary>
    public bool ReentryFallGrace { get; set; }

    /// <summary>#2276: how long the player has stood on ground since <see cref="ReentryFallGrace"/> was set — the grace
    /// ends after a short settle, so the fall report that rides in with the landing still finds it.</summary>
    public double ReentryGroundedSeconds { get; set; }

    // --- "Back to my ship" gates (#2286) ---

    /// <summary>Gate clock (server uptime plus the time the world stood held, #2558) of the last blow this player was part
    /// of on foot — a hit they landed on a creature, a machine or a bandit, or damage one of those did to them. "In a
    /// fight" for <c>ReturnToShipRules.CombatGraceSeconds</c> after it. Negative infinity = never.</summary>
    public double LastCombatAt { get; set; } = double.NegativeInfinity;

    /// <summary>Gate clock (as <see cref="LastCombatAt"/>) of the last position report that advanced it (several reports
    /// within one tick share it; the first one measures the speed). 0 = none yet.</summary>
    public double LastMoveAt { get; set; }

    /// <summary>Vertical speed (blocks per second, + up) between the last two position reports in different ticks — the
    /// server's reading of whether this player is falling right now (the client owns on-foot movement and reports only
    /// positions). Reset when the player is set down somewhere by the server.</summary>
    public float VerticalSpeed { get; set; }

    // --- Station affordances (#1070/#1072) ---

    /// <summary>What this client was last told: stations in reach, vitals, last blow, presence, blueprints, samples.</summary>
    public PlayerSessionSync Sync { get; } = new();

    /// <summary>Server uptime of the last answered LocateStationIntent (rate limit).</summary>
    public double LastStationLocateAt { get; set; } = -1;

    /// <summary>Server uptime when this player was last told that a flowing quench hardens only the surface
    /// of a lava body (#1727). A flood over a trench crusts hundreds of cells in a few ticks — one sentence
    /// per episode, not one per block.</summary>
    public double LastFlowQuenchTold { get; set; } = double.NegativeInfinity;

    public PlayerSession(int connectionId, PlayerState state)
    {
        ConnectionId = connectionId;
        State = state;
        Flight = new PlayerSessionFlight(state);
    }
}
