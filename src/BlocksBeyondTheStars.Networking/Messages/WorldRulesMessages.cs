// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Networking.Messages;

/// <summary>The words of <see cref="ServerRules.Hunger"/>.</summary>
public static class HungerRule
{
    /// <summary>An empty stomach costs health.</summary>
    public const string On = "On";

    /// <summary>The food bar runs down, but nothing happens at zero (an Adventure world).</summary>
    public const string Harmless = "Harmless";

    /// <summary>Nobody gets hungry; the bar stays full.</summary>
    public const string Off = "Off";
}

/// <summary>
/// The active world rule set, sent to a client right after it joins so it can show the
/// server's mode/rules and explain when an action is blocked by them.
/// </summary>
public sealed class ServerRules
{
    public string GameMode { get; set; } = string.Empty;
    public string Pvp { get; set; } = string.Empty;

    /// <summary>#2972: allies and crew mates can hurt each other in PvP. EMPTY from a server that predates on-foot PvP — the
    /// client then hides the PvP rows.</summary>
    public string FriendlyFire { get; set; } = string.Empty;
    public string AggressiveAliens { get; set; } = string.Empty;
    public string EnvironmentalHazards { get; set; } = string.Empty;
    public string DeathPenalty { get; set; } = string.Empty;
    public bool KeepInventoryOnDeath { get; set; }

    /// <summary>When true, a ship defeated in space combat is recovered intact to base (casual safety net);
    /// when false it is left a wreck the owner must repair before flying again.</summary>
    public bool KeepShipOnDeath { get; set; } = true;
    public bool OxygenEnabled { get; set; }

    /// <summary>#4535: how much oxygen a body on foot uses per second in this world, before gear and parts — the Body page tells
    /// from it how long a full tank lasts. 0 from a server that predates it, or where nobody breathes from the tank.</summary>
    public float OxygenDrainPerSecond { get; set; }

    /// <summary>What the food bar means for the receiver, a word of <see cref="HungerRule"/>: "On", "Harmless" or "Off".
    /// EMPTY from a server that predates it: the client then goes by "On".</summary>
    public string Hunger { get; set; } = string.Empty;

    public bool AdminCheatsActive { get; set; }

    // World options (live-editable by the world admin; shown in the in-game settings section).
    public string CreatureAbundance { get; set; } = string.Empty;
    public string PlanetEnemies { get; set; } = string.Empty;
    public string SpaceNpcEnemies { get; set; } = string.Empty;
    public string AlienUfos { get; set; } = string.Empty;
    public string Bandits { get; set; } = string.Empty;

    /// <summary>#4668: "Off" while the WORLD's own mode is Sandbox — then no machine, robber or animal on foot attacks anybody,
    /// not even a player with a Survival mode of their own (<see cref="GameMode"/> is the receiver's, <see cref="PlanetEnemies"/>
    /// the admin's setting, so neither says it). Else "On". EMPTY from a server that predates it: the client goes by the other
    /// values alone.</summary>
    public string FootHostiles { get; set; } = string.Empty;

    /// <summary>Instant Travel world option: when true the travel screen may quick-travel anywhere; when
    /// false it is limited to bodies the player has already landed on (default).</summary>
    public bool InstantTravel { get; set; }

    /// <summary>Auto-aim world option (#693): when true (default) weapons acquire targets in a forward cone
    /// automatically; when false only the entity under the crosshair can be hit (manual aiming).</summary>
    public bool AutoAim { get; set; } = true;

    /// <summary>Starter-teleporter world option (#1056): when true every joining player is handed a suit
    /// teleporter (multiplayer convenience); default false.</summary>
    public bool StarterTeleporter { get; set; }

    /// <summary>"Back to my ship" world option (#2286): "On" when the pause menu may offer the rescue teleport back aboard
    /// the own ship, "Off" when the world has it switched off. EMPTY from a server that predates the rule (it would drop
    /// the intent anyway) — the client then hides the button and the world-options row, like <see cref="WorldTextures"/>.</summary>
    public string ReturnToShip { get; set; } = string.Empty;

    /// <summary>#2269: machines catch up for at most this many minutes of a world's absence (0 = off); -1 from a server
    /// that predates the rule — the client then hides the row.</summary>
    public int MachineCatchUpMinutes { get; set; } = -1;

    /// <summary>#2996: base cores one player may found on one body; -1 from a server that predates the rule (row hidden).</summary>
    public int BasesPerWorld { get; set; } = -1;

    /// <summary>#2999: the base and station yield in percent (0 = off); -1 from a server that predates the rule (row hidden).</summary>
    public int BaseYieldPercent { get; set; } = -1;

    /// <summary>World textures (#1958): "Admins" when the world's admins may publish textures for everyone,
    /// "Off" when the world has them switched off. EMPTY from a server that predates the feature — the client
    /// then hides everything about world textures.</summary>
    public string WorldTextures { get; set; } = string.Empty;

    /// <summary>Posters (#4144): who may hang camera photos on walls — the world's rule as its name, "Auto", "Off",
    /// "Admins" or "Everyone" (the values of <c>PosterPolicy</c>). EMPTY from a server that predates posters — the
    /// client then hides the rule row and does not offer hanging.</summary>
    public string Posters { get; set; } = string.Empty;

    /// <summary>What <see cref="Posters"/> comes to for THIS player on this server right now ("Auto" resolved, the
    /// player's admin right applied): true when a poster they hang would be accepted by the rule.</summary>
    public bool PostersAllowed { get; set; }

    /// <summary>Signs (#4249): who may put up wooden signs with text — "Auto", "Off", "Admins" or "Everyone" (the values of
    /// <c>SignPolicy</c>). EMPTY from a server that predates signs — the client then hides the rule row and does not offer
    /// putting one up.</summary>
    public string Signs { get; set; } = string.Empty;

    /// <summary>What <see cref="Signs"/> comes to for THIS player right now: true when a sign they put up (or write on) would
    /// be accepted by the rule.</summary>
    public bool SignsAllowed { get; set; }

    /// <summary>Frontier-danger world option (#1122): when true, machines in the outermost frontier tier
    /// spawn as the tougher variant. Opt-in risk dial; the frontier's richness is unconditional.</summary>
    public bool FrontierDanger { get; set; }

    /// <summary>Visitors-at-the-base world option (#1224): when true, bandit scouts occasionally look at a
    /// founded base whose owner is home (zone edge only, never inside, never destructive). Opt-in.</summary>
    public bool BaseVisitors { get; set; }

    /// <summary>"Friendly visitors" world option (#2602): "On" when a neighbour, a travelling merchant or a lost traveller
    /// now and then visits a base whose owner is home, "Off" when the world switched them off. EMPTY from a server that
    /// predates the rule — the client then hides the world-options row.</summary>
    public string FriendlyVisitors { get; set; } = string.Empty;

    /// <summary>"Incidents" world option (#4152, the random mini events): "Off", "Rare" or "Normal". EMPTY from a server that
    /// predates the rule — the client then hides the world-options row.</summary>
    public string Incidents { get; set; } = string.Empty;

    /// <summary>"Sleep until morning" world option (#4848): "Off", "One", "Two", "Three" or "All" — how many players must choose
    /// it in a bed. EMPTY from a server that predates the rule — the client then hides the world-options row and the choice.</summary>
    public string NightSkip { get; set; } = string.Empty;

    /// <summary>The asteroid fields of the world (#4922): "Off", "VeryRare", "Rare", "Normal" or "Frequent" — how many rocks one
    /// has. EMPTY from a server that predates them — the client then hides the row.</summary>
    public string AsteroidFields { get; set; } = string.Empty;

    /// <summary>The world's tutorial rule (#2466): "Auto", "OptIn", "Off" or "Courses" (#2498, "Short courses only" — an older
    /// client does not know the word and hides the row). EMPTY from a server that predates it.</summary>
    public string TutorialPolicy { get; set; } = string.Empty;

    /// <summary>The festivals world rule (#3001): "On" or "Off". EMPTY from a server that predates the festivals — the client
    /// then hides the world-rules row, the HUD chip and the mood.</summary>
    public string Festivals { get; set; } = string.Empty;

    /// <summary>The festival the world admin switched on by hand (#3001, <c>/festival</c>), or empty for "the calendar".</summary>
    public string FestivalPick { get; set; } = string.Empty;

    /// <summary>The festivals on right now (#3001), the primary one first — after the operator's override, the world rule, a
    /// manual pick and the calendar. Empty when none is on (or from an older server). Since #3021 this is the RECEIVING
    /// player's list: only the festivals they celebrate ("My festivals"), the one that leads the chip and the mood first
    /// (#3022 priority).</summary>
    public string[] ActiveFestivals { get; set; } = System.Array.Empty<string>();

    /// <summary>#3021/#3022: the festival is switched on by hand (a world admin's <c>/festival &lt;key&gt;</c> or the operator's
    /// key) — it shows for everybody whatever their selection, and its mood on every day, not only the core days.</summary>
    public bool FestivalForced { get; set; }

    /// <summary>The world's story pace (#2472): "Sparse", "Normal" or "Dense" (<c>GameRules.StoryDensity</c>). EMPTY from a
    /// server that predates the live edit — the client then hides the world-rules row.</summary>
    public string StoryDensity { get; set; } = string.Empty;

    /// <summary>The world's main story (#2506): the running world story's pack id, or "none" — filled only for a world admin,
    /// and only by a server whose <see cref="StorySelectIntent"/> keeps progress (switching back restores the story where it
    /// stopped). EMPTY from an older server, whose switch started the story over, and for everyone else — the client then
    /// shows no "Main story" row.</summary>
    public string MainStory { get; set; } = string.Empty;

    /// <summary>Whether the server accepts/relays live voice chat (opt-in; default off on dedicated servers).
    /// When false the client keeps voice capture disabled and shows voice comms as unavailable.</summary>
    public bool VoiceChatEnabled { get; set; }

    /// <summary>The EFFECTIVE chat screening mode of this world ("Open", "Filtered" or "Safe" — the world rule
    /// after the operator's server-wide switch, #1207), so a client can label the chat box accordingly. Older
    /// servers leave it empty.</summary>
    public string ChatMode { get; set; } = string.Empty;

    /// <summary>Per-player mode overrides (#1121), parallel to <see cref="PlayerModeValues"/> — the online
    /// players' names, filled only when the RECEIVER is a world admin (they feed the Character-tab
    /// "player modes" rows). Empty for everyone else. Note <see cref="GameMode"/> above is already the
    /// receiver's EFFECTIVE mode, override included.</summary>
    public string[] PlayerModeNames { get; set; } = System.Array.Empty<string>();

    /// <summary>Current override per player in <see cref="PlayerModeNames"/>: "None", "Survival" or "Creative".</summary>
    public string[] PlayerModeValues { get; set; } = System.Array.Empty<string>();
}

/// <summary>Client → server (world admin only): live-edits the gameplay world options — creature
/// abundance and the three enemy activities. Values are <c>AlienActivity</c> names; empty = leave
/// unchanged. The server applies, persists into the save's rules and re-broadcasts ServerRules.</summary>
public sealed class SetWorldRulesIntent
{
    public string CreatureAbundance { get; set; } = string.Empty;
    public string PlanetEnemies { get; set; } = string.Empty;
    public string SpaceNpcEnemies { get; set; } = string.Empty;
    public string AlienUfos { get; set; } = string.Empty;
    public string Bandits { get; set; } = string.Empty;

    /// <summary>Instant Travel toggle: "On"/"Off" to set it, empty to leave unchanged.</summary>
    public string InstantTravel { get; set; } = string.Empty;

    /// <summary>Keep-inventory-on-death toggle: "On"/"Off" to set it, empty to leave unchanged.</summary>
    public string KeepInventoryOnDeath { get; set; } = string.Empty;

    /// <summary>Keep-ship-on-death toggle: "On"/"Off" to set it, empty to leave unchanged.</summary>
    public string KeepShipOnDeath { get; set; } = string.Empty;

    /// <summary>Environmental-hazards tier: "Off"/"Light"/"Normal"/"Hard" to set it, empty to leave
    /// unchanged (#670) — the live switch for the temperature survival hazard.</summary>
    public string EnvironmentalHazards { get; set; } = string.Empty;

    /// <summary>Auto-aim toggle (#693): "On"/"Off" to set it, empty to leave unchanged.</summary>
    public string AutoAim { get; set; } = string.Empty;

    /// <summary>Starter-teleporter toggle (#1056): "On"/"Off" to set it, empty to leave unchanged.</summary>
    public string StarterTeleporter { get; set; } = string.Empty;

    /// <summary>"Back to my ship" toggle (#2286): "On"/"Off" to set it, empty to leave unchanged.</summary>
    public string ReturnToShip { get; set; } = string.Empty;

    /// <summary>#2972: the PvP mode — "Off"/"DuelsOnly"/"GroupBased"/"On" — empty to leave unchanged.</summary>
    public string Pvp { get; set; } = string.Empty;

    /// <summary>#2972: friendly fire, "On"/"Off" to set it, empty to leave unchanged.</summary>
    public string FriendlyFire { get; set; } = string.Empty;

    /// <summary>#2269: the machines' catch-up in minutes (one of <c>CrystalNetRules.CatchUpChoicesMinutes</c>); -1 = unchanged.</summary>
    public int MachineCatchUpMinutes { get; set; } = -1;

    /// <summary>#2996: bases per world (one of <c>BaseRules.BasesPerWorldChoices</c>); -1 = unchanged.</summary>
    public int BasesPerWorld { get; set; } = -1;

    /// <summary>#2999: the base yield in percent (one of <c>BaseRules.YieldChoicesPercent</c>); -1 = unchanged.</summary>
    public int BaseYieldPercent { get; set; } = -1;

    /// <summary>World-textures toggle (#1958): "On"/"Off" to set it, empty to leave unchanged.</summary>
    public string WorldTextures { get; set; } = string.Empty;

    /// <summary>Poster rule (#4144): "Auto", "Off", "Admins" or "Everyone" to set it, empty to leave unchanged.</summary>
    public string Posters { get; set; } = string.Empty;

    /// <summary>Sign rule (#4249): "Auto", "Off", "Admins" or "Everyone" to set it, empty to leave unchanged.</summary>
    public string Signs { get; set; } = string.Empty;

    /// <summary>Frontier-danger toggle (#1122): "On"/"Off" to set it, empty to leave unchanged.</summary>
    public string FrontierDanger { get; set; } = string.Empty;

    /// <summary>Visitors-at-the-base toggle (#1224): "On"/"Off" to set it, empty to leave unchanged.</summary>
    public string BaseVisitors { get; set; } = string.Empty;

    /// <summary>Friendly-visitors toggle (#2602): "On"/"Off" to set it, empty to leave unchanged.</summary>
    public string FriendlyVisitors { get; set; } = string.Empty;

    /// <summary>The incidents rule (#4152): "Off"/"Rare"/"Normal" to set it, empty to leave unchanged.</summary>
    public string Incidents { get; set; } = string.Empty;

    /// <summary>The "Sleep until morning" rule (#4848): "Off"/"One"/"Two"/"Three"/"All" to set it, empty to leave unchanged.</summary>
    public string NightSkip { get; set; } = string.Empty;

    /// <summary>The asteroid fields (#4922): "Off"/"VeryRare"/"Rare"/"Normal"/"Frequent" to set them, empty to leave
    /// unchanged.</summary>
    public string AsteroidFields { get; set; } = string.Empty;

    /// <summary>The tutorial rule (#2466): "Auto"/"OptIn"/"Off"/"Courses" (#2498) to set it, empty to leave unchanged.</summary>
    public string TutorialPolicy { get; set; } = string.Empty;

    /// <summary>The festivals rule (#3001): "On"/"Off" to set it, empty to leave unchanged.</summary>
    public string Festivals { get; set; } = string.Empty;

    /// <summary>The manual festival pick (#3001): a festival key to switch that one on, "calendar" to let the calendar decide
    /// again, empty to leave unchanged.</summary>
    public string FestivalPick { get; set; } = string.Empty;

    /// <summary>The story pace (#2472): "Sparse"/"Normal"/"Dense" to set it, empty to leave unchanged.</summary>
    public string StoryDensity { get; set; } = string.Empty;
}

/// <summary>Client → server (#3021, "My festivals"): which festivals the player celebrates. Sent at every join and whenever the
/// setting changes, like <see cref="SetNpcCallsIntent"/>: the server greets, starts challenge packs and grows pumpkins, so it
/// must know. Not saved (the selection is a per-installation setting). A client that never sends it gets the default
/// (the big world festivals and the ones of its join locale).</summary>
public sealed class SetFestivalPrefsIntent
{
    /// <summary>The preset number (<c>FestivalPreset</c>: 0 big + language, 1 all, 2 language, 3 none, 4 custom).</summary>
    public int Preset { get; set; }

    /// <summary>The player's own list of festival keys (preset custom only).</summary>
    public string[] Custom { get; set; } = System.Array.Empty<string>();

    /// <summary>The language the "my language" part follows (the client's current locale); empty = the join locale.</summary>
    public string Locale { get; set; } = string.Empty;
}
