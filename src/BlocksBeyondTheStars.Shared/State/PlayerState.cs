// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Missions;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Shared.State;

/// <summary>Permission level (technical requirements / `anf_admin_einstellungen.md` §10–11).</summary>
public enum PlayerRole
{
    Player,
    Moderator,
    Admin,
    WorldAdmin,
}

/// <summary>
/// Authoritative per-player state owned by the server. The client only renders a view
/// of this; it never decides these values itself.
/// </summary>
public sealed class PlayerState
{
    public string PlayerId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;

    public Vector3f Position { get; set; } = Vector3f.Zero;
    public float Yaw { get; set; }
    public float Pitch { get; set; }

    /// <summary>The celestial-body id of the world this player is on (empty until the join places them).
    /// Persisted so a save/load returns the player to the body they were last on, at <see cref="Position"/>
    /// there — not always the home world. The session mirrors this via <c>PlayerSession.CurrentLocationId</c>.</summary>
    public string CurrentLocationId { get; set; } = string.Empty;

    /// <summary>The landing pad this player holds on <see cref="CurrentLocationId"/>, or -1 for none. Persisted
    /// (#848): the pad is where the ship is parked, and pads are scattered across the whole globe — without it a
    /// reload re-parked the ship on the first free pad (pad 0 in singleplayer) while the player was restored at
    /// their saved position on the pad they actually landed on, i.e. "my ship is gone". The session mirrors this
    /// via <c>PlayerSession.AssignedPadIndex</c>; the join revalidates it against live occupancy.</summary>
    public int LandingPadIndex { get; set; } = -1;

    /// <summary>#3069: the player-built base pad this player holds on <see cref="CurrentLocationId"/> — its cell as
    /// "x,y,z" — or empty for none (then <see cref="LandingPadIndex"/> names a communal pad). Persisted like the index:
    /// the ship is re-parked on it after a reload; the join revalidates it.</summary>
    public string LandingBasePad { get; set; } = string.Empty;

    /// <summary>#4795: the open ground this player's ship stands on (or stood on before it took off) as the text of a
    /// <c>FreeLandingSpot</c> ("&lt;bodyId&gt;|x,y,z", y = the deck height), or empty for none. At most one of this,
    /// <see cref="LandingBasePad"/> and <see cref="LandingPadIndex"/> is set. Persisted like them; it is checked again every time the
    /// ship is put down.</summary>
    public string LandingFreeSpot { get; set; } = string.Empty;

    /// <summary>#4790: the player was flying a ship over a planet when this was saved: <see cref="Position"/> is then a place in the
    /// air and never one to stand on — the next join puts them aboard their parked ship. Persisted.</summary>
    public bool InAirFlight { get; set; }

    /// <summary>#4790: the player came to the body they are at without landing on it — by a dive into its sky or by a jump into its
    /// system. Visit, missions and story count at the first landing there. Persisted.</summary>
    public bool BodyNotBooked { get; set; }

    /// <summary>Where the player respawns — the heal-tank in their ship's Medbay.</summary>
    public Vector3f RespawnPoint { get; set; } = Vector3f.Zero;

    /// <summary>Player-chosen home spawn (issue #461): set with E at a placed heal tank in a base or
    /// station; empty body id = none set. Unlike <see cref="RespawnPoint"/> (the ship heal-tank cache,
    /// rewritten on every transit) this is body-qualified and only ever written by the player's explicit
    /// choice — the death flow offers it as a respawn option (issue #462) and falls back to the ship
    /// when it is gone.</summary>
    public string CustomSpawnBodyId { get; set; } = string.Empty;

    /// <summary>The stored home-spawn position on <see cref="CustomSpawnBodyId"/>.</summary>
    public Vector3f CustomSpawnPoint { get; set; } = Vector3f.Zero;

    /// <summary>Display label for the custom spawn (base/station name at set time; purely cosmetic).</summary>
    public string CustomSpawnLabel { get; set; } = string.Empty;

    /// <summary>#4744: the player's own bed — the head cell on <see cref="CustomSpawnBodyId"/> as "x,y,z", or empty when the
    /// home spawn is no bed of a base (or was set before this field existed).</summary>
    public string CustomSpawnBed { get; set; } = string.Empty;

    /// <summary>#2263: the signal receiver this player's remote control flips, as "locationId|x,y,z" (empty = unpaired).
    /// One pairing per player — the remote is a switch in the pocket.</summary>
    public string RemoteReceiver { get; set; } = string.Empty;

    public float Health { get; set; } = 100f;
    public float Oxygen { get; set; } = 100f;
    public float SuitEnergy { get; set; } = 100f;

    /// <summary>Satiation 0..100 (survival): drains over time, refilled by eating; at 0 you starve.</summary>
    public float Hunger { get; set; } = 100f;

    /// <summary>The player's personal inventory: the quick-bar (slots 0..8) and the backpack — <see cref="PersonalSlots"/>
    /// since #2110 (9 + 27, the nine-wide grid; older saves are widened on load).</summary>
    public Inventory Inventory { get; set; } = new(PersonalSlots);

    /// <summary>Slots of the personal inventory (#2110: 36, was 24).</summary>
    public const int PersonalSlots = 36;

    /// <summary>The suit's worn gear by <see cref="EquipSlot"/> (#2110). Gear works only while it sits here.</summary>
    public Inventory Equipment { get; set; } = new(EquipSlots.Count);

    /// <summary>False until the one-time migration moved the gear of a pre-#2110 save from the backpack into the slots
    /// (<see cref="SuitEquipment.MigrateIntoSlots"/>, run by the server on join). Persisted.</summary>
    public bool EquipmentInitialised { get; set; }

    /// <summary>Currently selected hotbar slot index.</summary>
    public int SelectedHotbarSlot { get; set; }

    /// <summary>Blueprint keys the player has unlocked (gates crafting/building).</summary>
    public HashSet<string> UnlockedBlueprints { get; set; } = new();

    /// <summary>Lifetime tallies the achievements watch (counter name → count) — see
    /// <c>AchievementCounters</c>. Kept as a plain counter bag so a new achievement over an existing counter
    /// needs no server change, and so progress survives across sessions. Persisted.</summary>
    public Dictionary<string, int> AchievementCounters { get; set; } = new();

    /// <summary>Achievement keys already earned (and paid out). Persisted, so an achievement can never be
    /// awarded twice.</summary>
    public HashSet<string> Achievements { get; set; } = new();

    /// <summary>Research knowledge earned by scanning new things. A permanent <b>threshold</b> — unlocking a
    /// blueprint needs <c>KnowledgePoints &gt;= KnowledgeCost</c> but never spends it (item 11), and it can be
    /// taught to other players without losing any.</summary>
    public int KnowledgePoints { get; set; }

    /// <summary>The value of <see cref="Credits"/> for a character that never had a wallet (a save from before the currency):
    /// the server hands such a character the starting balance once, when it loads.</summary>
    public const int NoWallet = -1;

    /// <summary>The wallet (epic #4243): the game's one currency, a number on the player — never an item, never lost on death,
    /// never demanded by bandits, never part of what other players are sent. Earned and spent inside the game only.</summary>
    public int Credits { get; set; }

    /// <summary>Per-recipient cumulative knowledge this player has already taught (receiverId → points given),
    /// so the same knowledge can't be handed back and forth to inflate totals (item 11). Persisted.</summary>
    public Dictionary<string, int> KnowledgeGivenTo { get; set; } = new();

    /// <summary>What each NPC remembers about this player (item 14): NPC key → relationship score + recent
    /// interaction log. Persisted; feeds item 15's dialog backend.</summary>
    public Dictionary<string, NpcRelationship> NpcMemory { get; set; } = new();

    /// <summary>How much the world may call this player over the radio (#1119) — a player PREFERENCE the
    /// server persists (the server initiates the calls, so a client-only setting could not silence them).
    /// Defaults to All; set via <c>SetNpcCallsIntent</c> from the client's Comfort settings.</summary>
    public NpcCallsMode NpcCallsMode { get; set; } = NpcCallsMode.All;

    /// <summary>Subjects already scanned (e.g. "creature:sp0", "block:iron_ore") — only new scans pay knowledge.</summary>
    public HashSet<string> Scanned { get; set; } = new();

    /// <summary>#3007: the cells (packed x/y/z) this player scanned a block or plant at, so a challenge counts distinct things
    /// ("scan ten conifers") and not one tree ten times. Bounded (<see cref="ScannedCellsCap"/>, the oldest forgotten) and
    /// persisted additively — an older build drops it, and a tree may then count once more.</summary>
    public List<long> ScannedCells { get; set; } = new();

    public const int ScannedCellsCap = 4096;

    /// <summary>#3023: the trees (the packed cell of each trunk's foot) this player scanned, so "scan 25 conifers" counts trees
    /// and not the many needle cells of one crown. Bounded (<see cref="ScannedTreesCap"/>, the oldest forgotten) and persisted
    /// additively.</summary>
    public List<long> ScannedTrees { get; set; } = new();

    public const int ScannedTreesCap = 2048;

    /// <summary>#3083: how many festival blocks (the pumpkins) the spawner has laid for this player, keyed
    /// <c>&lt;festival&gt;:&lt;year&gt;</c> — the per-player budget of one festival occurrence, so a harvested field stays empty
    /// and next year's festival starts fresh. Only the current year's keys are kept. Persisted additively: an older build
    /// drops it, and the budget then starts over once.</summary>
    public Dictionary<string, int> FestivalSpawnsLaid { get; set; } = new(StringComparer.Ordinal);

    /// <summary>Display name captured at scan time per <see cref="Scanned"/> entry, backing the Codex
    /// "Discoveries" chapter (#484). Needed because creature/tree/flora species are generated PER WORLD
    /// (seed + planet type), so a species id scanned on one planet cannot be resolved to its coined name
    /// from anywhere else — the name has to be remembered when it is known. Entries scanned before this
    /// existed simply have none, and the client falls back to the raw key. Persisted.</summary>
    public Dictionary<string, string> ScannedNames { get; set; } = new();

    /// <summary>Where each <see cref="Scanned"/> entry was found (#1843): ledger key → body + system, captured
    /// at scan time like <see cref="ScannedNames"/>. Entries scanned before this existed (or that the galaxy
    /// could not place — a ship interior) simply have none; the join backfill derives a site for keys that
    /// embed a body id (<c>place:</c>, <c>monument:</c>). Written on the FIRST scan only. Persisted.</summary>
    public Dictionary<string, ScanSite> ScannedWhere { get; set; } = new();

    /// <summary>The enemies this player has met (#2971, <see cref="Definitions.EnemyCatalog"/> keys) — each fills its entry in
    /// the Codex's "Enemies" chapter; the rest show "???". Persisted.</summary>
    public HashSet<string> EnemiesMet { get; set; } = new();

    /// <summary>Suit ration dispenser: food loaded here is auto-eaten when hunger runs low. Small capacity.</summary>
    public Inventory RationStore { get; set; } = new(RationStoreSlots);

    /// <summary>Number of slots in the ration dispenser.</summary>
    public const int RationStoreSlots = 5;

    /// <summary>#4198: the player's personal locker — opens at ANY parcel station of the world
    /// (<see cref="Definitions.ParcelLockers"/>), lives with the player and never with a block. Persisted with the player
    /// record; never sent in presence or per-tick messages (the crate screen asks for it while it is open).</summary>
    public Inventory ParcelLocker { get; set; } = new(Definitions.ParcelLockers.Slots);

    /// <summary>True when the player is currently aboard their ship (enables cargo crafting).</summary>
    public bool AboardShip { get; set; } = true;

    /// <summary>True while the player is on an EVA spacewalk — floating outside the ship in a space
    /// instance. The ship bond (<see cref="AboardShip"/>) stays set, but life support does not apply:
    /// the suit runs on its own air, so oxygen drains until the player boards the ship/station again.</summary>
    public bool InEva { get; set; }

    /// <summary>True while the on-foot player has climbed above the planet's atmosphere into space
    /// (item 10): zero-g float, suit oxygen drains (no air to breathe up here), and a space sky. Cleared
    /// when they descend back below the atmosphere line. Not persisted.</summary>
    public bool AboveAtmosphere { get; set; }

    /// <summary>True while the suit's climate control is fighting extreme heat/cold/vacuum (#666) —
    /// i.e. the temperature hazard is actively draining suit energy (or, once it's empty, health).
    /// Runtime-only HUD signal (mirrored in the player-state update); not persisted.</summary>
    public bool SuitClimateActive { get; set; }

    /// <summary>The exposure meter 0..1 (2026-09, Titas): on a type with timed cold/heat, time spent outside fills it;
    /// ship, station, base air and warmth drain it again; at 1 the cold or heat starts to hurt. 0 on every other world.</summary>
    public float Exposure { get; set; }

    /// <summary>Which life support keeps this player breathing right now (#794): 0 none (own suit tank /
    /// the world's own air), 1 ship cabin, 2 station, 3 base (zone cube or sealed room), 4 factory hall, 5 sky city,
    /// 6 the DISTRU suit's filter, 7 the bubble round the woken Grand Technician, 8 the same bubble once this player knows its
    /// name (#4924). Runtime-only HUD
    /// signal (mirrored in the player-state update, computed by the oxygen tick); not persisted.</summary>
    public byte LifeSupportSource { get; set; }

    /// <summary>Permission level; the world creator becomes <see cref="PlayerRole.WorldAdmin"/>.
    /// <para>Note there is deliberately no "fleet admin" value here: this field is persisted in the save, and
    /// saves are downloadable and re-uploadable by players, so an operator-level role stored here would travel
    /// into worlds the operator does not control. Fleet admin is config-only — see
    /// <c>ServerConfig.FleetAdminPlayers</c>.</para></summary>
    public PlayerRole Role { get; set; } = PlayerRole.Player;

    /// <summary>ISO-8601 UTC timestamp of when this player was last online — stamped on join, on disconnect and on every
    /// world save while they play — so the admin player list can show "last seen" for players who are not online
    /// (issue #488), and the next join can tell how long they were away (the welcome-back, #2595). Empty for records
    /// written before this existed. Persisted in the player blob, so no schema change was needed.</summary>
    public string LastSeenUtc { get; set; } = string.Empty;

    /// <summary>Name verification: SHA-256 hex of the per-install secret the name's first join presented.
    /// Later joins under this name must present the matching token. Empty = unclaimed (legacy save or a
    /// tokenless client) — the next join that brings a token claims the name. Persisted.</summary>
    public string NameTokenHash { get; set; } = string.Empty;

    /// <summary>Hosted worlds: the one-time welcome (rules + beta notice) was already shown to this player
    /// on this world — greet once, not on every join. Persisted.</summary>
    public bool HostedWelcomeShown { get; set; }

    /// <summary>Stealth field active (from a stealth suit) — creatures/enemies ignore the player. Not persisted.</summary>
    public bool Stealthed { get; set; }

    /// <summary>Jetpack firing (client-driven) — the server drains suit energy while true. Not persisted.</summary>
    public bool Jetpacking { get; set; }

    /// <summary>Gliding (#2296, client-driven): the glider is open while falling — mirrored into the presence broadcast so
    /// other players see the wing. Costs no energy. Not persisted.</summary>
    public bool Gliding { get; set; }

    /// <summary>Sitting on a chair-shaped cell (#806, client-driven) — pure pose state mirrored into the
    /// presence broadcast so other players see a seated avatar. Not persisted.</summary>
    public bool Seated { get; set; }

    /// <summary>Hanging on a wall or a ladder (#2193, client-driven) — pure pose state mirrored into the presence
    /// broadcast so other players see a climbing avatar. Not persisted.</summary>
    public bool Climbing { get; set; }

    /// <summary>Crouching / sneaking (#2435, client-driven) — pure pose state mirrored into the presence broadcast so
    /// other players see a squatting avatar. The crouch itself (capsule, speed, eye height) is the client's. Not persisted.</summary>
    public bool Crouching { get; set; }

    /// <summary>Where the energy rope gun's rope is stuck right now (#2319), or null — set by an accepted shot, cleared by
    /// the release intent, a hotbar change, a respawn, or any state the rope cannot hold in (aboard, seated, a train,
    /// space). Mirrored into the presence so other players see the rope; the pull itself is the client's movement.
    /// Not persisted.</summary>
    public Vector3f? RopeAnchor { get; set; }

    /// <summary>The seat cell (canonical) this player sits on (#2122), so no NPC and no second player sits down into
    /// them. Null while standing, on a train seat, and for a seated older client that sent no cell. Not persisted.</summary>
    public Vector3i? SeatCell { get; set; }

    /// <summary>#4573: where this player lies in a bed, or null while up — pure pose state for the others (the body itself
    /// stays where it stood, beside the bed). Set by the lie-down intent, cleared by getting up or sitting down; the presence
    /// shows it only while the player is still beside that bed, on foot and alive. Not persisted.</summary>
    public BedPlace? RestPlace { get; set; }

    // Session cheat toggles (admin only, server-authoritative; not persisted).
    public bool GodMode { get; set; }
    public bool Fly { get; set; }
    public bool InstantBuild { get; set; }

    /// <summary>Per-player mode override (#1121), set by the world admin (<c>/mode</c> or the Character tab):
    /// this player plays Creative or Survival regardless of the world's mode — the rule getters consult it
    /// via the <c>GameRules.*For</c> twins. None = the world's mode. Persisted, so the kid's creative
    /// override survives a rejoin without the admin re-issuing it.</summary>
    public Configuration.PlayerModeOverride ModeOverride { get; set; } = Configuration.PlayerModeOverride.None;

    /// <summary>Hostiles (machines, bandits, aggressive fauna) treat this player as not there: god mode,
    /// cloak — or a per-player Creative override (#1121). A Sandbox world (the Creative game mode) is the
    /// world's rule, not the player's: the server's <c>HostilesIgnore</c> adds it (#2712).</summary>
    public bool IgnoredByHostiles => GodMode || Stealthed || ModeOverride == Configuration.PlayerModeOverride.Creative
        || Bio.PlayerEffects.Of(Effects, Bio.BioEffect.Stealth) > 0f; // #2202: a stealth preparation, for as long as it lasts

    public bool IsAdmin => Role is PlayerRole.Admin or PlayerRole.WorldAdmin;

    /// <summary>Accepted missions and their progress.</summary>
    public List<MissionProgress> Missions { get; set; } = new();

    /// <summary>The villagers' personal wishes per place (#2601): place location key (<c>settle_&lt;hash&gt;</c>) → the
    /// lanes' counters and givers. A held wish is also an ordinary row in <see cref="Missions"/>. Persisted additively:
    /// an older build drops it on re-save — the lanes then start over, a held wish stays in the mission list.</summary>
    public Dictionary<string, WishLedger> Wishes { get; set; } = new(StringComparer.Ordinal);

    /// <summary>One-time progression milestones the ship AI (VEGA) has seen this player reach — the legacy onboarding
    /// stages ("vega:stage:N", since #2469 only double-written by the tutorial pack for older builds), advisor once-hints
    /// ("vega:hint:&lt;key&gt;") and restored memory fragments ("vega:mem:N"), and the story keys (<c>story:&lt;pack&gt;:…</c>,
    /// e.g. the tutorial's steps and chapters). Server-authoritative, persisted; append-only except a pack chapter's
    /// replay keys, which go when the replay ends.</summary>
    public HashSet<string> Milestones { get; set; } = new();

    /// <summary>The running counters of this player's ACTIVE story-pack steps (#2466, synthesis §5.6): key
    /// <c>&lt;pack&gt;:&lt;step&gt;</c> (<c>StoryPackKeys.ProgressKey</c>), value = events counted since the step activated.
    /// An entry exists exactly while the step is active (an armed react step or an open extra included) and is removed
    /// when it completes, so the map holds a handful of entries at most. Done/skipped states live in
    /// <see cref="Milestones"/>. Persisted additively: an older build drops it on re-save — a running count restarts,
    /// nothing else is lost.</summary>
    public Dictionary<string, int> StepProgress { get; set; } = new(StringComparer.Ordinal);

    /// <summary>The story the player pinned to the objective chip (#2466): a pack id, or empty = automatic (the chip
    /// order of synthesis §5.3). Persisted additively like <see cref="StepProgress"/>.</summary>
    public string TrackedStoryId { get; set; } = string.Empty;

    /// <summary>#4868: the player's own choice for the guided path (<see cref="Content.PathModes"/>): empty = never chosen,
    /// the world's default counts (<see cref="WorldMetadata.GuidedPathDefault"/>). Persisted additively; an older build drops
    /// it on re-save and the default counts again.</summary>
    public string PathMode { get; set; } = string.Empty;

    /// <summary>#4866: the seconds this player really played, over all sessions (1 Hz; not while the world is held, not while
    /// they neither move nor look around). Persisted additively.</summary>
    public int ActivePlaySeconds { get; set; }

    /// <summary>#4866: when a story step was through for the first time — key <c>&lt;pack&gt;:&lt;step&gt;</c>, value
    /// <see cref="ActivePlaySeconds"/> then (at least 1), negative when it was skipped. Persisted additively.</summary>
    public Dictionary<string, int> StepTimes { get; set; } = new(StringComparer.Ordinal);

    /// <summary>#4832: the basic training's step (<see cref="StepProgress"/> key) that stands still, and the seconds of play
    /// without progress on it, over all sessions — until VEGA has mentioned "Start the story now". Persisted additively; an
    /// older build drops both on re-save, and the time starts over.</summary>
    public string TrainingIdleStep { get; set; } = string.Empty;

    /// <inheritdoc cref="TrainingIdleStep"/>
    public int TrainingIdleSeconds { get; set; }

    /// <summary>#4909: the settlement the story's "help a settlement" points at, or null before one was named. Persisted
    /// additively; an older build drops it on re-save, and the nearest one is named again.</summary>
    public StorySettlement? StorySettlement { get; set; }

    /// <summary>#3904: the world (location id) of the rune gate this player crossed to the other side through; empty = no
    /// entry gate remembered (the player is on our side). Set at the crossing, cleared at the return. Persisted
    /// additively, so a save written while its player was over there puts them back at the gate on our side at the next
    /// join; an older build drops it on re-save — the player then simply stands where they were, on our side.</summary>
    public string OtherSideGateLocation { get; set; } = string.Empty;

    /// <summary>#3904: the centre of that gate (the middle of its rune stones) — the marker on compass and map.</summary>
    public Vector3f OtherSideGate { get; set; } = Vector3f.Zero;

    /// <summary>#3904: where the player stood when they crossed — the spot a forced return and the next join put them
    /// back on (the gate's centre lies between the stones, no place to stand).</summary>
    public Vector3f OtherSideEntry { get; set; } = Vector3f.Zero;

    /// <summary>The <c>custom</c> anchors of the cutscenes committed to this player but not confirmed yet (#2459): key
    /// <c>&lt;pack&gt;/&lt;id&gt;</c> (the ledger's id, an instance id for a template). A scene re-offered at the next join
    /// frames the same place again; the entry goes when the scene is confirmed. Persisted additively like
    /// <see cref="StepProgress"/>.</summary>
    public Dictionary<string, CutsceneAnchor> CutsceneAnchors { get; set; } = new(StringComparer.Ordinal);

    /// <summary>Celestial bodies this player has physically arrived ON (landed via manual flight, hyperjump
    /// or quick-travel). With the Instant Travel world rule OFF, the menu's quick-travel is limited to these
    /// bodies — a never-visited world must be reached by flying there and landing. Server-authoritative,
    /// persisted. The body the player is currently on always counts even if absent here (legacy saves).</summary>
    public HashSet<string> LandedBodies { get; set; } = new();

    /// <summary>Star systems this player has entered — landed on a body there, or warped in on a hyperjump.
    /// A known system reveals its bodies + mini star map on the travel screen; an unknown one is a single
    /// "jump here" entry until visited. Server-authoritative, persisted. The current system always counts.</summary>
    public HashSet<string> KnownSystems { get; set; } = new();

    /// <summary>#3997, hidden star map: rolled systems this player has CHARTED without entering them — neighbours of a system
    /// they entered, radar finds, a wormhole's scanned far end, the system of a place the story named. A charted (or
    /// entered, <see cref="KnownSystems"/>) system is on their star map and a jump target; every other rolled system is
    /// hidden from them. Only read in a world created with <c>WorldDescription.HiddenStarMap</c>. Server-authoritative,
    /// persisted additively (an older save reads empty).</summary>
    public HashSet<string> ChartedSystems { get; set; } = new();

    /// <summary>#2952: this player's own names for star systems, planets and moons — place id (a system or body id) →
    /// name. Private: only this player is ever sent them (the star map's <c>CustomName</c>), so nobody else can read
    /// them. A place can be named once it was visited (<see cref="LandedBodies"/>, <see cref="KnownSystems"/>); no
    /// entry = the generated name. The generated name stays the key everywhere (sun colour, flora, trades).
    /// Server-authoritative, persisted.</summary>
    public Dictionary<string, string> PlaceNames { get; set; } = new(StringComparer.Ordinal);

    /// <summary>Coarse explored-map cells per celestial body (#1113): body id → bitmap, one bit per
    /// <see cref="BlocksBeyondTheStars.Shared.World.ExploredMap.CellChunks"/>²-chunk cell (dimensions derive
    /// from the body's circumference — see <c>ExploredMap.GridFor</c>). A cell is set when its terrain was
    /// ever streamed to this player, so the planet map's fog stays lifted across sessions. Server-
    /// authoritative, persisted; never cleared. Bounded: ≤ ~1 KB even for the largest body.</summary>
    public Dictionary<string, byte[]> ExploredCells { get; set; } = new();

    /// <summary>#4800: the map cells per celestial body this player has seen from the air — body id → bitmap on the same grid as
    /// <see cref="ExploredCells"/>, which stays what was walked. Server-authoritative, persisted; never cleared.</summary>
    public Dictionary<string, byte[]> AirSeenCells { get; set; } = new();

    /// <summary>#4800: the places this player knows from the air — <c>&lt;bodyId&gt;|&lt;kind&gt;#&lt;index&gt;</c> → 1 = seen from the
    /// air (a question mark on the map), 2 = been there on foot (its name). Server-authoritative, persisted.</summary>
    public Dictionary<string, int> PlaceSightings { get; set; } = new(StringComparer.Ordinal);

    /// <summary>Minigame keys the player has "downloaded" from data cubes found on planets — their personal
    /// arcade collection, playable from the in-game menu. Server-authoritative, persisted; never removed once
    /// set. The keys are opaque to the server (the client maps them to bundled HTML/JS games); they carry no
    /// gameplay effect, so this is pure cosmetic progression like a collectible. Mirrors <see
    /// cref="UnlockedBlueprints"/>.</summary>
    public HashSet<string> UnlockedGames { get; set; } = new();

    /// <summary>Creatures the player has tamed — named companions bound to the world they were tamed on
    /// (design: <c>docs/developer/CREATURE_TAMING.md</c>). Present as followers only while the owner is on that
    /// body; otherwise stored. Server-authoritative, persisted in the player blob.</summary>
    public List<TamedCreature> TamedCreatures { get; set; } = new();

    /// <summary>Species already tamed at least once — signature <c>"&lt;bodyId&gt;:&lt;speciesId&gt;"</c>, so the
    /// first-tame knowledge bonus is paid once per species (mirrors <see cref="Scanned"/>). Persisted.</summary>
    public HashSet<string> TamedSpecies { get; set; } = new();

    /// <summary>#2097: every creature species scanned, per world — <c>"&lt;locationId&gt;:&lt;speciesId&gt;"</c>. Species ids
    /// repeat across planets and <see cref="Scanned"/> is global, so the clone tank asks this set. Persisted.</summary>
    public HashSet<string> ScannedCreatureSites { get; set; } = new();

    /// <summary>The sample case (#2201): every harvest also yields a sample that carries its species seed, kept here so the
    /// backpack stays free and no recipe has to tell one plant fibre from another. Persisted.</summary>
    public Inventory SampleCase { get; set; } = new(Bio.BioRules.SampleCaseSlots);

    /// <summary>The status effects the player is under (#2202), counted down by the server. Persisted, so logging out wastes
    /// nothing.</summary>
    public List<Bio.ActiveEffect> Effects { get; set; } = new();

    /// <summary>What is left of the shield cushion (#2202): extra health on top of the 100 that damage takes first. It is
    /// gone when its effect ends. Persisted with the effect.</summary>
    public float Shield { get; set; }

    /// <summary>Hover speeders this player has deployed into the world — packable single-seat vehicles bound to
    /// the body they were deployed on (like <see cref="TamedCreatures"/>). They materialise as live entities only
    /// while the owner is on that body; otherwise stored here. Server-authoritative, persisted in the player blob.</summary>
    public List<DeployedSpeeder> DeployedSpeeders { get; set; } = new();

    /// <summary>The player's own vehicle designs, built at a vehicle workshop (#4260): vehicle kind (<c>speeder</c>,
    /// <c>boat</c>) → the design's code (<see cref="Definitions.VehicleDesign"/>). A kind without an entry shows the
    /// standard design. The blocks a design was built from are held by it and come back when it is rebuilt or reset.
    /// Server-authoritative, persisted in the player blob; absent in older saves ⇒ empty.</summary>
    public Dictionary<string, string> VehicleDesigns { get; set; } = new();

    /// <summary>Runtime only: the id of the speeder this player is currently piloting (empty = on foot). Cleared
    /// on (re)join so a reload never starts the player "inside" a speeder; never meaningfully persisted.</summary>
    public string InSpeeder { get; set; } = string.Empty;

    /// <summary>#2113: the train frame the player rides in (<c>RailRules.FrameId</c>, empty = on foot), the seat (−1 =
    /// standing) and the wagon-local offset the client last reported. The server derives <see cref="Position"/> from the
    /// wagon pose plus this offset every tick while aboard. Never persisted as a bond: a reload puts the player on foot.</summary>
    public string InTrain { get; set; } = string.Empty;
    public int TrainSeat { get; set; } = -1;
    public float TrainLocalX { get; set; }
    public float TrainLocalY { get; set; }
    public float TrainLocalZ { get; set; }

    /// <summary>Named map markers this player saved (#1217) — per world, capped server-side at 8 per world.
    /// Shared ones are shown to allies + crew on the same body while this player is online. Persisted.</summary>
    public List<PlayerMarker> Markers { get; set; } = new();

    /// <summary>#2997: other players' bases this player has found — "&lt;body&gt;|x|y|z" of the core cell. Only a discovered base
    /// (and every own or allied one) is in the base list the server sends. A key whose base is gone is simply never matched.
    /// #4191: the spaceports of the cities this player has been to live in the same set, under a key of another form
    /// (<see cref="Definitions.CityLandingFields.KeyOf"/>, "port|&lt;body&gt;|x|z") — only their landing fields are in the pad
    /// list the server sends. Persisted, additive.</summary>
    public HashSet<string> DiscoveredBases { get; set; } = new();

    /// <summary>Titled free-text notes this player wrote (#1844) — private, capped server-side at 20. Persisted.</summary>
    public List<PlayerNote> Notes { get; set; } = new();

    /// <summary>The ids of every ship in this player's fleet, in order — the index over the per-ship save rows
    /// (#848). Before this, only the ACTIVE ship was saved and the fleet was rebuilt from scratch on every join,
    /// so a crafted ship or a claimed wreck was silently deleted by the next load. Empty in pre-#848 saves,
    /// which then migrate through the legacy single-ship key. Server-authoritative, persisted.</summary>
    public List<string> FleetShipIds { get; set; } = new();

    /// <summary>Which ship of <see cref="FleetShipIds"/> the player was flying, so a reload hands back the ship
    /// they chose rather than always the first one. Empty (or unknown) falls back to the first ship in the fleet.</summary>
    public string ActiveShipId { get; set; } = string.Empty;

    /// <summary>The player's custom pixel face, drawn in the in-game face editor and shown on this player's
    /// avatar to everyone (cosmetic). Encoded as a compact string of 16×16 palette indices (one hex char per
    /// pixel, index 0 = transparent); empty = no custom face (the default procedural eyes/mouth are used). The
    /// string is opaque to the server — the client owns the palette + rendering. Server-authoritative,
    /// persisted; relayed to other players via the <c>PlayerFace</c> message (not the 10 Hz presence stream).</summary>
    public string FacePixels { get; set; } = string.Empty;

    // Avatar body paint (#874): the pixel paintings for torso, arms, legs and the suit helmet — the face's
    // siblings. Same lifecycle as FacePixels: opaque hex strings (concatenated 32×32 palette-index chunks,
    // see BodyPaint), empty = not painted, server-authoritative, persisted, relayed via PlayerBodyPaint.
    public string TorsoPixels { get; set; } = string.Empty;
    public string ArmPixels { get; set; } = string.Empty;
    public string LegPixels { get; set; } = string.Empty;
    public string HelmetPixels { get; set; } = string.Empty;

    /// <summary>The player's own looks for tools (#1963): base item key → <see cref="ToolLook"/> payload. Like the
    /// face and the body paint it belongs to the player (not to the item), is server-validated, persisted and
    /// relayed via <c>PlayerToolLook</c>. At most <see cref="ToolLook.MaxLooksPerPlayer"/>.</summary>
    public Dictionary<string, string> ToolLooks { get; set; } = new(System.StringComparer.Ordinal);

    /// <summary>The body-paint painting for a <see cref="BodyPaint"/> part index (empty for unknown parts).</summary>
    public string GetBodyPaint(int part) => part switch
    {
        BodyPaint.Torso => TorsoPixels,
        BodyPaint.Arms => ArmPixels,
        BodyPaint.Legs => LegPixels,
        BodyPaint.Helmet => HelmetPixels,
        _ => string.Empty,
    };

    /// <summary>Stores the body-paint painting for a <see cref="BodyPaint"/> part index (unknown parts ignored).</summary>
    public void SetBodyPaint(int part, string pixels)
    {
        switch (part)
        {
            case BodyPaint.Torso: TorsoPixels = pixels; break;
            case BodyPaint.Arms: ArmPixels = pixels; break;
            case BodyPaint.Legs: LegPixels = pixels; break;
            case BodyPaint.Helmet: HelmetPixels = pixels; break;
        }
    }
}
