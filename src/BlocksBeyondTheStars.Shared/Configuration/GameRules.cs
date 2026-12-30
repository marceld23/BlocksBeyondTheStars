// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Shared.Configuration;

/// <summary>
/// How much the optional AI mission backend may do (technical requirements /
/// `anf_mission_editor.md` §11.2). The game always works with AI off.
/// </summary>
public enum AiLevel
{
    Off,
    TextOnly,
    Suggest,
    Auto,
}

/// <summary>Primary game mode for a world.</summary>
public enum GameMode
{
    Survival,
    Creative,
}

/// <summary>Per-player mode override (#1121): lets one player in a shared world play by different
/// mode-derived rules than the world's <see cref="GameMode"/> — a parent keeps survival while the kid
/// free-crafts and flies. None = play the world's mode. Set by the world admin, persisted per player.</summary>
public enum PlayerModeOverride
{
    None,
    Survival,
    Creative,
}

public enum PvpMode
{
    Off,
    DuelsOnly,
    GroupBased,
    On,
}

public enum AlienActivity
{
    Off,
    Rare,
    Normal,
    Frequent,
    Extreme,
}

public enum HazardLevel
{
    Off,
    Light,
    Normal,
    Hard,
}

public enum OxygenConsumption
{
    Off,
    Slow,
    Normal,
    Fast,
}

public enum HungerConsumption
{
    Off,
    Slow,
    Normal,
    Fast,
}

public enum DeathPenalty
{
    None,
    Light,
    Normal,
    Hard,

    /// <summary>#3765, the death rule of a Hard Survival world: the things stay at the place of death as with
    /// <see cref="Hard"/>, and a player who dies on foot on a world does not wake up at the ship — they watch until
    /// another player brings them back with a medkit (<c>Shared.Definitions.FallenRules</c>). Appended, so the
    /// stored values of the others keep their meaning.</summary>
    Revive,
}

public enum StructureDamageMode
{
    Off,
    WithRights,
    On,
}

// --- Space flight / combat / enemy settings (anf_space_flight.md §13) ---

public enum SpaceCombatMode { Off, PvE, Pvp, Both }

public enum ShipWeaponMode { Off, MiningOnly, NpcsOnly, PvpAllowed, All }

public enum AsteroidDestructionMode { Off, MiningOnly, WeaponsAllowed }

public enum DockingMode { Off, FriendsOnly, RequestRequired, Free }

public enum LandingZoneProtection { Off, StartZoneOnly, All }

/// <summary>How fast the active story unfolds (P8 world option): scales the progress score, so a denser
/// setting reveals beats + the finale sooner without changing the pack. <see cref="Normal"/> is the pack's
/// authored pacing.</summary>
public enum StoryDensity { Sparse, Normal, Dense }

/// <summary>Whether the tutorial pack runs in this world (#2466, synthesis §5.3 "Weltregel"): <see cref="Auto"/> (default)
/// starts it for every new player, who can skip or switch it off at any time; <see cref="OptIn"/> lists it and starts it
/// only on the player's request (veteran servers); <see cref="Off"/> does not offer it; <see cref="Courses"/> ("Short courses
/// only", #2498) skips the basic training silently for every new player (no card, no line, no achievement — the story starts
/// at once) and keeps the short courses, offered at their moment. Nothing forces it — every step, chapter and the pack stay
/// skippable. Governs packs of kind <c>tutorial</c> only; the world story is <see cref="GameRules.StoryId"/>. Appended values
/// only: saves store the number (<c>Courses</c> = 3, which an older server reads as Auto — a graceful downgrade).</summary>
public enum TutorialPolicy { Auto, OptIn, Off, Courses }

/// <summary>How often the random mini events come (#4152, <see cref="GameRules.Incidents"/>): <see cref="Off"/> never,
/// <see cref="Rare"/> about one per 60–90 minutes of play, <see cref="Normal"/> (default) about one per 30–45 minutes.
/// Appended values only: saves store the number.</summary>
public enum IncidentFrequency { Off, Rare, Normal }

/// <summary>How the server screens text chat (#1207, kid safety). <see cref="Filtered"/> masks profanity, drops
/// slurs/hate terms and masks personal data (phone numbers, e-mails, links); <see cref="Safe"/> additionally drops
/// any line carrying personal data; <see cref="Open"/> relays everything as typed. The operator's
/// <c>ServerConfig.ChatFilter</c> (<c>BBS_CHAT_FILTER</c>) can switch screening off for the whole server (private
/// family LAN) or force Safe everywhere (public fleet) regardless of this rule.</summary>
public enum ChatMode { Open, Filtered, Safe }

/// <summary>Who may hang camera photos on walls as posters (#4144). A poster is a picture a player supplies, and the
/// server cannot tell a game photo from anything else, so whoever runs a world needs a switch. <see cref="Auto"/>
/// (default) means <see cref="Everyone"/> in singleplayer and on self-hosted servers and <see cref="Off"/> on an instance
/// of the hosted-worlds fleet, where strangers meet; <see cref="Off"/> stops new posters but keeps the hung ones visible
/// and lets them be taken down; <see cref="Admins"/> lets only the world's admins hang them. Appended values only: saves
/// store the number, and a save without the field reads Auto.</summary>
public enum PosterPolicy { Auto = 0, Off = 1, Admins = 2, Everyone = 3 }

/// <summary>Who may put up wooden signs with text (#4249). Unlike a photo, a sign's text goes through the chat screen like
/// every other line a player writes, so <see cref="Auto"/> (default) means <see cref="Everyone"/> everywhere — on the
/// hosted-worlds fleet too. <see cref="Off"/> stops new signs and edits but keeps the standing ones and lets them be taken
/// down; <see cref="Admins"/> lets only the world's admins put them up. Appended values only: saves store the number, and
/// a save without the field reads Auto.</summary>
public enum SignPolicy { Auto = 0, Off = 1, Admins = 2, Everyone = 3 }

/// <summary>
/// Authoritative world rules (technical requirements / `anf_admin_einstellungen.md`).
/// The admin sets these; the server enforces them; clients are told the active set on join.
/// </summary>
public sealed class GameRules
{
    public GameMode GameMode { get; set; } = GameMode.Survival;

    public PvpMode Pvp { get; set; } = PvpMode.Off;
    public bool FriendlyFire { get; set; }

    public AlienActivity AggressiveAliens { get; set; } = AlienActivity.Normal;
    public bool PassiveCreatures { get; set; } = true;

    /// <summary>Passive-fauna abundance (world options): scales each world's live-creature cap —
    /// Off = lifeless, Extreme ≈ double the normal population. Live-editable by the world admin.</summary>
    public AlienActivity CreatureAbundance { get; set; } = AlienActivity.Normal;

    public HazardLevel EnvironmentalHazards { get; set; } = HazardLevel.Normal;
    public OxygenConsumption OxygenConsumption { get; set; } = OxygenConsumption.Normal;

    /// <summary>How fast the player gets hungry (survival need); Off disables it entirely (as in Creative).
    /// A difficulty tier mirroring <see cref="OxygenConsumption"/> so admins can soften or sharpen it.</summary>
    public HungerConsumption HungerConsumption { get; set; } = HungerConsumption.Normal;

    /// <summary>Whether an empty stomach costs health. OFF is what makes a world an Adventure world (<see cref="WorldModes"/>):
    /// the food bar stays and runs down as set, but at zero nothing happens. Old saves deserialize without the field and keep
    /// the ON default.</summary>
    public bool HungerHurts { get; set; } = true;

    public DeathPenalty DeathPenalty { get; set; } = DeathPenalty.Light;
    public bool KeepInventoryOnDeath { get; set; }
    public bool KeepShipOnDeath { get; set; } = true;

    /// <summary><b>Not implemented yet</b> (#3225): no server code reads this rule, so every value behaves the same.
    /// It is meant to say whether players may damage what other players built; today that is decided by the base,
    /// station, factory and landing-pad protections alone. It can be set in <c>server.json</c> (<c>rules</c>) and the
    /// presets write it, but it changes nothing — implementing it is a separate feature decision.</summary>
    public StructureDamageMode AllowPlayerStructureDamage { get; set; } = StructureDamageMode.Off;

    /// <summary><b>Not implemented yet</b> (#3225): no server code reads this rule, so every value behaves the same.
    /// It is meant to say whether players' ship weapons may damage other players' ships; today another player's ship is
    /// no combat target at all, so a ship weapon never hits it. It can be set in <c>server.json</c> (<c>rules</c>) and
    /// the presets write it, but it changes nothing — implementing it is a separate feature decision.</summary>
    public StructureDamageMode ShipDamageByPlayers { get; set; } = StructureDamageMode.Off;

    public bool AdminCheats { get; set; }
    public bool AllowCheatsInSurvival { get; set; }
    public bool AllowCheatsInCreative { get; set; } = true;

    /// <summary>
    /// Free flight for everyone in this world — on by default in Creative/Sandbox worlds, off in Explorer.
    /// <para>
    /// Flight existed only as the admin cheat <c>/fly</c>, which no player ever found: a young tester asked
    /// for it in capitals ("FLIEEEEEEEEEEGEN — ich möchte das man wie in Minecraft Fliegen im Kreativ kann")
    /// while sitting in a Creative world with <c>Fly=false</c>. Anyone arriving from Minecraft expects the
    /// mode named "Creative" to fly, so the mode grants it rather than a chat command.
    /// </para>
    /// Independent of <see cref="AdminCheats"/> on purpose: this is a property of the WORLD, not a
    /// permission handed to one admin, so guests on a hosted creative world fly too.
    /// </summary>
    public bool CreativeFlight { get; set; }

    // --- Space flight / combat / enemies / docking / landing zones ---

    public bool FreeSpaceFlight { get; set; } = true;
    public SpaceCombatMode SpaceCombat { get; set; } = SpaceCombatMode.Off;
    public ShipWeaponMode ShipWeapons { get; set; } = ShipWeaponMode.Off;
    public AlienActivity SpaceNpcEnemies { get; set; } = AlienActivity.Off;
    /// <summary>Peaceful NPC trader ships landing on planets (#2603 — the first reader of this long-defined switch): when
    /// off, no trader ship sets down on an occupied body on its own (the planet-side scheduler). Traders flying through a
    /// space instance keep their own rules. Config-only (no world-options row).</summary>
    public bool NeutralNpcShips { get; set; } = true;
    public AlienActivity AlienUfos { get; set; } = AlienActivity.Off;
    public AlienActivity PlanetEnemies { get; set; } = AlienActivity.Normal;

    /// <summary>Story P4: when on, a fraction of the planet-enemy population spawns as the black flying
    /// <b>scan-drone</b> variant (hovering) instead of the walking three-eyed ground robot — so planets carry
    /// both machine types. Toggles the mix only; the total planet-enemy count stays governed by
    /// <see cref="PlanetEnemies"/>. Live-editable.</summary>
    public bool PlanetDrones { get; set; } = true;

    /// <summary>Count-neutral machine/wreck coupling (story P5): when on, planet machines bias their spawn
    /// position toward a nearby wreck (clustering there) and hit harder there — without changing HOW MANY
    /// spawn (the frequency sliders + cap are untouched). Off restores uniform spawning. Live-editable.</summary>
    public bool MachineWreckCoupling { get; set; } = true;

    /// <summary>Bandit activity: lone robbers on foot, bandit camps and bandit-ship ambushes in space.
    /// Scales encounter frequency and camp count; Off disables all three. Only active in Survival —
    /// bandit ships additionally require space combat + ship weapons so the player can always fight
    /// back (lesson from the unkillable-UFO bug). Live-editable.</summary>
    public AlienActivity Bandits { get; set; } = AlienActivity.Normal;

    /// <summary>Frontier danger (#1122, opt-in — default OFF everywhere except the `dangerous` preset):
    /// when on, planet machines in the outermost frontier tier spawn as the tougher variant. Pure risk
    /// dial — the frontier's RICHNESS (rare ores, extra vault/monument, better loot) is unconditional,
    /// this only decides whether the risk scales with it. Never touches blocks, never the home system;
    /// family/peaceful setups have PlanetEnemies Off and never see it. Live-editable.</summary>
    public bool FrontierDanger { get; set; }

    /// <summary>Visitors at the base (#1224, opt-in — default OFF everywhere except the `dangerous` preset):
    /// when on, a founded base whose owner is home is occasionally looked at by two bandit scouts. They stop
    /// at the zone edge, never enter, never demand, never damage a block, never take anything, and leave
    /// after a minute; hit one and it fights like any robber. Needs <see cref="Bandits"/> on and Survival.
    /// No launch lift on purpose: off is the correct reading of an old save. Live-editable.</summary>
    public bool BaseVisitors { get; set; }

    /// <summary>Friendly visitors (#2602, world option, default ON in every preset): about once per 1.5 in-game days a
    /// guest walks up to a base whose owner is at home by day — a villager of the nearest settlement, a travelling
    /// merchant or a lost traveller. They greet, wait a couple of minutes (talk, trade, a small present) and leave.
    /// Never hostile, never a combat target, never touches a block. Independent of <see cref="BaseVisitors"/> (the
    /// bandit scouts) and of every enemy setting. Live-editable by the world admin; old saves deserialize without the
    /// field and keep the ON default — no start-up lift needed.</summary>
    public bool FriendlyVisitors { get; set; } = true;

    /// <summary>Random mini events (#4152, world option, default <see cref="IncidentFrequency.Normal"/> in every preset): now
    /// and then something small happens — a short, optional mission (a drive failure, a crash-landed Tumbli ship, a lost
    /// young animal …). An incident never starts while a player is in danger, in a staged moment, in the basic training
    /// or right after story progress, and never in Creative mode. Live-editable by the world admin; old saves deserialize
    /// without the field and keep the Normal default — no start-up lift needed.</summary>
    public IncidentFrequency Incidents { get; set; } = IncidentFrequency.Normal;

    /// <summary>The active story pack for a fresh save (P8 world option): a pack id (e.g. "vega_protocol"),
    /// "none" to play sandbox with no story, or empty to use the built-in default pack. Only consulted when a
    /// save has no persisted story state yet; thereafter the admin switches packs live — every pack keeps its progress, and
    /// the switch writes the new choice here too (#2506), while the save's active story row decides at a restart.</summary>
    public string StoryId { get; set; } = string.Empty;

    /// <summary>Story pacing speed (P8 world option): how fast beats + the finale unfold. Set at world creation
    /// (<c>--story-density</c>, the world-creation "Stories" page) and baked into the save's rules; the world admin changes
    /// it live since #2472 (<c>SetWorldRulesIntent.StoryDensity</c>, the in-game world rules) — a denser pace reveals the
    /// beats its score has crossed at once, a slower one never takes a heard beat back.</summary>
    public StoryDensity StoryDensity { get; set; } = StoryDensity.Normal;

    /// <summary>Whether the tutorial pack runs in this world (#2466). Set at world creation (the <c>tutorial</c> option,
    /// <c>--tutorial auto|courses|optin|off</c>) and baked into the save's rules; the admin changes it live
    /// (<c>/tutorial policy</c>, <c>SetWorldRulesIntent.TutorialPolicy</c>). An older save without the field reads
    /// <see cref="TutorialPolicy.Auto"/> — the safe default; an older build that re-saves drops it back to Auto.</summary>
    public TutorialPolicy TutorialPolicy { get; set; } = TutorialPolicy.Auto;

    /// <summary>#3347: the side stories switched off for this world (pack ids) — the world-creation Stories page lists every
    /// installed side story with a switch, default on (<c>--disable-stories a,b</c>). A switched-off pack never starts in
    /// this world, and its lore, dialogs, texts and systems stay away; a player's own Journal opt-out stays on top. The festival
    /// stories follow the <see cref="Festivals"/> switch instead. Old saves deserialize without the field: every side story on.</summary>
    public System.Collections.Generic.List<string> DisabledStoryPacks { get; set; } = new();

    /// <summary>Multiplier applied to the story-progress score from <see cref="StoryDensity"/> (Dense reveals
    /// the arc sooner, Sparse later). Normal is 1.0 — the pack's authored pacing.</summary>
    public float StoryProgressScale => StoryDensity switch
    {
        StoryDensity.Sparse => 0.65f,
        StoryDensity.Dense => 1.5f,
        _ => 1f,
    };
    public AsteroidDestructionMode AsteroidDestruction { get; set; } = AsteroidDestructionMode.MiningOnly;
    public DockingMode ShipDocking { get; set; } = DockingMode.RequestRequired;
    public bool PersonalLandingZones { get; set; } = true;
    public LandingZoneProtection PersonalLandingZoneProtection { get; set; } = LandingZoneProtection.StartZoneOnly;

    /// <summary>Instant Travel (world option, default OFF): when ON, the travel screen can quick-travel to
    /// any world/station, even ones never visited. When OFF, quick-travel is limited to bodies the player
    /// has already physically landed on — a new world must be reached by flying there and landing (and a
    /// never-visited star system must be reached by a hyperjump into its flight space). Live-editable by the
    /// world admin.</summary>
    public bool InstantTravel { get; set; }

    /// <summary>Auto-aim (world option, default ON — issue #693): when ON, weapons acquire the best target in
    /// a forward cone automatically (kid/gamepad-friendly); when OFF the shot only hits what is actually under
    /// the crosshair, and the server validates the shot's aim direction strictly. Live-editable by the world
    /// admin. Old saves deserialize without the field and keep the ON default — no start-up lift needed.</summary>
    public bool AutoAim { get; set; } = true;

    /// <summary>Starter teleporter (world option, default OFF — issue #1056): when ON every player who joins
    /// without a suit teleporter is handed one, so a multiplayer crew can beam to each other (allies on the same
    /// body) and back to their ships without each grinding the blueprint first. Live-editable by the world admin;
    /// flipping it on also hands one to everyone online. Old saves deserialize without the field and keep the
    /// OFF default — no start-up lift needed.</summary>
    public bool StarterTeleporter { get; set; }

    /// <summary>"Back to my ship" (world option, default ON — issue #2286): the pause menu's way out for a player on
    /// foot who is lost, trapped in a cave or stranded on a summit — a free teleport back aboard their own ship,
    /// gated by the server (own ship landed on this body, not in a fight, not falling, one use per three minutes;
    /// <see cref="Definitions.ReturnToShipRules"/>). OFF makes a hard world hard: the `dangerous` preset turns it off.
    /// Live-editable by the world admin. Old saves deserialize without the field and keep the ON default.</summary>
    public bool ReturnToShip { get; set; } = true;

    /// <summary>Festivals (world option, default ON — #3001): the real-world calendar's festivals bring a mood, a few extra
    /// things in the world and a kid-friendly explanation (<c>data/festivals.json</c>). OFF switches all of that off for
    /// this world. Live-editable by the world admin; old saves deserialize without the field and keep the ON default, so
    /// every existing world gets the festivals without a lift. The operator's <c>--festivals</c> override sits above it.</summary>
    public bool Festivals { get; set; } = true;

    /// <summary>A festival the world admin switched on by hand (#3001, <c>/festival &lt;key&gt;</c>): its key, or empty for
    /// "the calendar decides". The no-FOMO rule made this one: nothing in a festival can be missed, because any festival
    /// can be played at any time. Persisted with the world's rules — a Halloween switched on in May stays on until
    /// <c>/festival calendar</c>. Ignored while <see cref="Festivals"/> is off.</summary>
    public string FestivalPick { get; set; } = string.Empty;

    /// <summary>Machines catch up (world option, minutes, default 60 — issue #2269): machines of the Crystal Net that were
    /// running when their world stopped ticking (nobody there) are credited the gap when it runs again, at most this many
    /// minutes — the drill has dug, the fabricator has crafted, bounded per machine. 0 = off. Old saves deserialize
    /// without the field and get the default.</summary>
    public int MachineCatchUpMinutes { get; set; } = Definitions.CrystalNetRules.CatchUpDefaultMinutes;

    /// <summary>Bases per world (world option, default 5 — issue #2996): how many base cores one player may found on one
    /// planet, moon or asteroid field (one of <see cref="Definitions.BaseRules.BasesPerWorldChoices"/>; 1 = the rule before
    /// 2026-10-29). Live-editable by the world admin; lowering it never removes a base that stands. Old saves deserialize
    /// without the field and get the default.</summary>
    public int BasesPerWorld { get; set; } = Definitions.BaseRules.BasesPerWorldDefault;

    /// <summary>Base yield (world option, percent, default 100 — issue #2999): how fast every base core and player station
    /// gathers resources (<see cref="Definitions.BaseRules.YieldChoicesPercent"/>: 0 = off, 50, 100, 200). Live-editable by
    /// the world admin. Old saves deserialize without the field and get the default.</summary>
    public int BaseYieldPercent { get; set; } = Definitions.BaseRules.YieldDefaultPercent;

    /// <summary>World textures (world option, default ON — issue #1958): when ON the world's admins may publish
    /// textures that every player of the save sees instead of the official ones; when OFF nothing may be
    /// published and the stored ones are not shown. Only admins ever publish — an override changes the world for
    /// everybody. Live-editable by the world admin. Old saves deserialize without the field and keep the ON
    /// default — no start-up lift needed.</summary>
    public bool WorldTextures { get; set; } = true;

    /// <summary>Posters (world option, #4144): who may hang camera photos on walls. Live-editable by the world admin
    /// (<c>SetWorldRulesIntent.Posters</c>) and settable by the operator (<c>posters</c> switch). Old saves deserialize
    /// without the field and read <see cref="PosterPolicy.Auto"/>.</summary>
    public PosterPolicy Posters { get; set; } = PosterPolicy.Auto;

    /// <summary>Signs (world option, #4249): who may put up wooden signs with text. Live-editable by the world admin
    /// (<c>SetWorldRulesIntent.Signs</c>) and settable by the operator (<c>signs</c> switch). Old saves deserialize without
    /// the field and read <see cref="SignPolicy.Auto"/>.</summary>
    public SignPolicy Signs { get; set; } = SignPolicy.Auto;

    /// <summary>Sleep until morning (world option, #4848): how many players must choose it in a bed before the night is skipped.
    /// Only the world's own clock moves. Live-editable by the world admin (<c>SetWorldRulesIntent.NightSkip</c>) and settable
    /// by the operator (<c>night-skip</c> switch). Old saves deserialize without the field and read
    /// <see cref="NightSkipRule.All"/>.</summary>
    public NightSkipRule NightSkip { get; set; } = NightSkipRule.All;

    /// <summary>The mode a player effectively plays (#1121): the world's <see cref="GameMode"/> unless the
    /// world admin gave them a per-player override. Every mode-derived rule below has a <c>…For</c> twin
    /// taking the player's override, so one family world can mix survival and creative players.</summary>
    public GameMode ModeFor(PlayerModeOverride over) => over switch
    {
        PlayerModeOverride.Survival => GameMode.Survival,
        PlayerModeOverride.Creative => GameMode.Creative,
        _ => GameMode,
    };

    /// <summary>Whether crafting consumes materials / needs stations (false in Creative).</summary>
    public bool CraftingCostsMaterials => CraftingCostsMaterialsFor(PlayerModeOverride.None);

    /// <summary>Per-player twin of <see cref="CraftingCostsMaterials"/> (#1121).</summary>
    public bool CraftingCostsMaterialsFor(PlayerModeOverride over) => ModeFor(over) != GameMode.Creative;

    /// <summary>Whether the suit consumes oxygen given the mode and setting.</summary>
    public bool OxygenEnabled => OxygenEnabledFor(PlayerModeOverride.None);

    /// <summary>Per-player twin of <see cref="OxygenEnabled"/> (#1121).</summary>
    public bool OxygenEnabledFor(PlayerModeOverride over)
        => ModeFor(over) != GameMode.Creative && OxygenConsumption != OxygenConsumption.Off;

    /// <summary>Oxygen drain per second derived from the configured rate. Softened again (Severin playtest —
    /// oxygen still felt punishing) — at Normal a full tank now lasts ~285s on foot (was ~200s, originally ~50s).
    /// The carried oxygen-tank upgrade (item.oxygen_tank_2, oxygenBonus) still adds meaningful time on top.</summary>
    public float OxygenDrainPerSecond => OxygenConsumption switch
    {
        OxygenConsumption.Slow => 0.18f,
        OxygenConsumption.Normal => 0.35f,
        OxygenConsumption.Fast => 0.7f,
        _ => 0f,
    };

    /// <summary>Whether the suit battery drains at all (#2432): powered tools, the beam, the teleporter, the jetpack and
    /// the cloak all spend suit energy — in Creative/Sandbox none of them does, like oxygen and hunger, and the server
    /// keeps the bar at the worn battery's maximum. Honours the per-player mode override (#1121).</summary>
    public bool SuitEnergyDrains => SuitEnergyDrainsFor(PlayerModeOverride.None);

    /// <summary>Per-player twin of <see cref="SuitEnergyDrains"/>.</summary>
    public bool SuitEnergyDrainsFor(PlayerModeOverride over) => ModeFor(over) != GameMode.Creative;

    /// <summary>Whether anything may hurt the player at all (#2712): false in Creative — the Sandbox of the new-world
    /// screen — where no air runs out (not even on a spacewalk), nothing burns, no fall hurts and no hostile attacks.
    /// Explorer and the Creative world mode (survival + free flight) keep every damage rule.</summary>
    public bool PlayerTakesDamage => PlayerTakesDamageFor(PlayerModeOverride.None);

    /// <summary>Per-player twin of <see cref="PlayerTakesDamage"/> (#1121).</summary>
    public bool PlayerTakesDamageFor(PlayerModeOverride over) => ModeFor(over) != GameMode.Creative;

    /// <summary>Whether the player's hunger drains given the mode and setting.</summary>
    public bool HungerEnabled => HungerEnabledFor(PlayerModeOverride.None);

    /// <summary>Per-player twin of <see cref="HungerEnabled"/> (#1121).</summary>
    public bool HungerEnabledFor(PlayerModeOverride over)
        => ModeFor(over) != GameMode.Creative && HungerConsumption != HungerConsumption.Off;

    /// <summary>Whether this player loses health on an empty stomach (<see cref="HungerHurts"/>).</summary>
    public bool StarvesFor(PlayerModeOverride over) => HungerEnabledFor(over) && HungerHurts;

    /// <summary>Hunger lost per second outside the ship, derived from the configured tier. Softened and tiered
    /// after Severin playtest #2 (nearly starved twice in the first minutes): at Normal a full bar now lasts
    /// ~333s on foot (was a flat ~200s), with Slow/Fast difficulty tiers mirroring <see cref="OxygenDrainPerSecond"/>.
    /// Aboard the ship or in a station hunger still refills, so a short mining trip no longer means starvation.</summary>
    public float HungerDrainPerSecond => HungerConsumption switch
    {
        HungerConsumption.Slow => 0.18f,
        HungerConsumption.Normal => 0.3f,
        HungerConsumption.Fast => 0.5f,
        _ => 0f,
    };

    /// <summary>Whether extreme heat/cold/vacuum stress the suit (issue #666): drains suit energy first,
    /// then slowly damages health. Off in Creative (like oxygen/hunger) and when the world's
    /// environmental-hazard tier is <see cref="HazardLevel.Off"/> — the in-game "Environmental hazards"
    /// world option is the switch.</summary>
    public bool TemperatureHazardsEnabled => TemperatureHazardsEnabledFor(PlayerModeOverride.None);

    /// <summary>Per-player twin of <see cref="TemperatureHazardsEnabled"/> (#1121).</summary>
    public bool TemperatureHazardsEnabledFor(PlayerModeOverride over)
        => ModeFor(over) != GameMode.Creative && EnvironmentalHazards != HazardLevel.Off;

    /// <summary>Per-player twin of <see cref="CreativeFlight"/> (#1121): an overridden player flies exactly
    /// when the mode they effectively play is Creative; None falls back to the world flag, so the world's
    /// own creative-flight setting keeps governing everyone without an override.</summary>
    public bool CreativeFlightFor(PlayerModeOverride over)
        => over == PlayerModeOverride.None ? CreativeFlight : ModeFor(over) == GameMode.Creative;

    /// <summary>Difficulty multiplier applied to the temperature drain AND exposure damage (issue #666).
    /// Normal is the tuning baseline (ice world ≈ 10 min suit buffer with no gear).</summary>
    public float HazardSeverityFactor => EnvironmentalHazards switch
    {
        HazardLevel.Light => 0.5f,
        HazardLevel.Hard => 1.75f,
        _ => 1f,
    };

    /// <summary>Text-chat screening for this world (#1207). Defaults to <see cref="ChatMode.Filtered"/>, so
    /// every world — including saves from before the rule existed, which deserialize the default — screens chat
    /// unless the operator turns it off server-wide. Family presets use <see cref="ChatMode.Safe"/>.</summary>
    public ChatMode ChatMode { get; set; } = ChatMode.Filtered;

    /// <summary>Whether admin cheats may be used at all, given mode + toggles.</summary>
    public bool CheatsAllowed => AdminCheats &&
        (GameMode == GameMode.Creative ? AllowCheatsInCreative : AllowCheatsInSurvival);

    public GameRules Clone()
    {
        var copy = (GameRules)MemberwiseClone();
        copy.DisabledStoryPacks = new System.Collections.Generic.List<string>(DisabledStoryPacks ?? new System.Collections.Generic.List<string>()); // #3347: never shared
        return copy;
    }
}
