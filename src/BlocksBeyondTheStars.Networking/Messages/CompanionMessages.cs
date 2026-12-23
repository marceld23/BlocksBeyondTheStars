// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Networking.Messages;

/// <summary>Client → server: the player's response in an in-progress taming ritual on a creature. The
/// ritual itself is started/refreshed by right-clicking the <c>creature_translator</c> gadget (which sends
/// the usual <see cref="UseGadgetIntent"/>); this carries the chosen response to the creature's current
/// need. <see cref="Response"/> ∈ "feed" | "calm" | "approach" | "space" | "cancel".</summary>
public sealed class TameRespondIntent
{
    public string CreatureId { get; set; } = string.Empty;
    public string Response { get; set; } = string.Empty;
}

/// <summary>Server → client: the live state of a taming attempt — the creature's decoded mood + what it
/// wants now, plus the trust earned so far. Drives the taming HUD prompt. All text fields are localization
/// keys the client resolves.</summary>
public sealed class TameProgress
{
    public string CreatureId { get; set; } = string.Empty;
    public string CreatureName { get; set; } = string.Empty; // coined species name (the animal's "kind")
    public bool Active { get; set; }                          // false = no/ended attempt (client closes the prompt)
    public string MoodKey { get; set; } = string.Empty;      // creature.tame.mood.*
    public string NeedKey { get; set; } = string.Empty;      // creature.tame.need.* (the response it wants now)
    public string BaitKey { get; set; } = string.Empty;      // creature.tame.bait.* when the need is "feed" (else empty)
    public string BaitItem { get; set; } = string.Empty;     // the exact bait item key it wants (when need is "feed")
    public string MessageKey { get; set; } = string.Empty;   // creature.tame.msg.* feedback line for this step
    public int Trust { get; set; }
    public int Required { get; set; }
}

/// <summary>Server → client: a taming attempt finished (success or failure). On success it carries the new
/// companion id + the knowledge awarded.</summary>
public sealed class TameResult
{
    public string CreatureId { get; set; } = string.Empty;
    public bool Success { get; set; }
    public string CompanionId { get; set; } = string.Empty;
    public string CompanionName { get; set; } = string.Empty;
    public string MessageKey { get; set; } = string.Empty;   // creature.tame.msg.*
    public int KnowledgeGained { get; set; }
    public int KnowledgeTotal { get; set; }

    /// <summary>#3361: a name the story suggests for the new companion ("Muffin" for the Soundi) — the client's name prompt
    /// shows it as a hint and prefills it. Empty = no suggestion (every ordinary tame). Additive: an older client ignores it
    /// and prefills <see cref="CompanionName"/>, which then carries the same name.</summary>
    public string SuggestedName { get; set; } = string.Empty;
}

/// <summary>Client → server (#3344): who of the player's companions follows. One companion (<see cref="CompanionId"/>) or,
/// with <see cref="All"/>, every one of them ("Take all" / "Leave all"). A planet pet that does not follow stays home on its
/// world; a travelling companion (robot, Rudolpho, the Soundi) waits on board. <see cref="SetHomeHere"/> instead makes the
/// spot where the player stands the home of a present planet pet (<see cref="Following"/> is then ignored). An older
/// server drops the tag (every companion keeps following).</summary>
public sealed class SetCompanionFollowIntent
{
    public string CompanionId { get; set; } = string.Empty;
    public bool Following { get; set; } = true;
    public bool All { get; set; }
    public bool SetHomeHere { get; set; }
}

/// <summary>Client → server: open the Companions menu tab (asks for the player's full companion roster).</summary>
public sealed class RequestCompanionsIntent
{
}

/// <summary>Client → server: rename a companion you own.</summary>
public sealed class SetCompanionNameIntent
{
    public string CompanionId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;

    /// <summary>#3035: the name is written on a name tag — the server takes one <c>name_tag</c> from the backpack and the
    /// companion wears it for good (its name floats as a hologram). Additive: an older server ignores it and simply renames.</summary>
    public bool UseNameTag { get; set; }
}

/// <summary>Client → server: release a companion (untame it — it returns to the wild).</summary>
public sealed class ReleaseCompanionIntent
{
    public string CompanionId { get; set; } = string.Empty;
}

/// <summary>Feeds a companion one bait item to raise its bond (#1225). The server picks whichever bait the
/// player is carrying and answers with a refreshed companion list.</summary>
public sealed class FeedCompanionIntent
{
    public string CompanionId { get; set; } = string.Empty;
}

/// <summary>#3394: E at the player's own robot companion — the server answers with a <see cref="ShipAiLine"/> spoken by the
/// robot (<see cref="ShipAiLine.Speaker"/> "robot", <see cref="ShipAiLine.SpeakerName"/> its name), or with VEGA's question
/// and the robot's answer. Only the sender's own robot within reach talks; anything else is ignored silently, and a short
/// cooldown keeps a held key from flooding the panel. An older server drops the unknown id (the robot stays silent).</summary>
public sealed class TalkToCompanionIntent
{
    /// <summary>The companion's id (<c>NetCompanion.Id</c>); empty = the sender's robot.</summary>
    public string CompanionId { get; set; } = string.Empty;
}

/// <summary>#3398/#3399: E at the own robot while holding a weapon or a jetpack — ONE of the item in hotbar
/// <see cref="Slot"/> goes to the robot (<c>RobotGear</c>); a weapon or jetpack it already had comes back into the backpack
/// (refused while there is no room). Only the sender's own robot within reach takes it; anything else is ignored. An older
/// server drops the unknown id (the item stays in the hand).</summary>
public sealed class GiveCompanionGearIntent
{
    /// <summary>The companion's id (<c>NetCompanion.Id</c>); empty = the sender's robot.</summary>
    public string CompanionId { get; set; } = string.Empty;

    /// <summary>The hotbar slot holding the item.</summary>
    public int Slot { get; set; }
}

/// <summary>#3398/#3399: "Take back" in the Companions tab — the robot's <see cref="Piece"/> (<c>RobotGear.WeaponPiece</c> or
/// <c>RobotGear.JetpackPiece</c>) comes back into the backpack; refused while the backpack is full.</summary>
public sealed class TakeCompanionGearIntent
{
    /// <summary>The companion's id (<c>NetCompanion.Id</c>).</summary>
    public string CompanionId { get; set; } = string.Empty;

    /// <summary>Which piece: "weapon" or "jetpack".</summary>
    public string Piece { get; set; } = string.Empty;
}

/// <summary>A tamed companion as shown in the Companions menu — enough of its descriptor to draw a small
/// procedural portrait, plus its name, home world and bond.</summary>
public sealed class NetCompanion
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string SpeciesName { get; set; } = string.Empty;  // coined species name
    public string HomeBodyId { get; set; } = string.Empty;
    public string HomeBodyName { get; set; } = string.Empty;
    public bool Present { get; set; }                         // currently materialised near the player
    public int Bond { get; set; }

    /// <summary>Whether feeding would do something right now (#1225): the player carries bait, the bond is
    /// not already full and the animal is not still chewing the last one. Additive field — the button is
    /// dimmed rather than failing silently, and an older server simply leaves it false.</summary>
    public bool CanFeed { get; set; }

    /// <summary>#3344: the player takes it along. True by default, so an older server (which knows no choice) reads as
    /// "everyone follows", which is what it does.</summary>
    public bool Following { get; set; } = true;

    /// <summary>#3344: a travelling companion (robot, Rudolpho, the Soundi) — it follows to every world, and when it does
    /// not follow it waits on board instead of staying home. The client no longer guesses this from the body plan.</summary>
    public bool Roams { get; set; }

    /// <summary>#4025: a pet that travels along (the duel-won Soundi): while it follows it comes to every world; when it does
    /// not follow it stays home on <see cref="HomeBodyId"/>, like any planet pet. It takes a pet slot. Additive — an older
    /// server leaves it false.</summary>
    public bool TravellingPet { get; set; }

    /// <summary>#3344: the companion's kind (<c>TamedCreature.Kind</c>): empty for a tamed animal, "robot", "reindeer",
    /// "soundi" — picks the wording of the tab's buttons (switch off, send home, on board).</summary>
    public string Kind { get; set; } = string.Empty;

    /// <summary>#3398: the weapon the robot carries (an item key; empty = none) — the tab shows it with "Take back". Additive.</summary>
    public string GearWeapon { get; set; } = string.Empty;

    /// <summary>#3399: the jetpack the robot wears (an item key; empty = none). Additive.</summary>
    public string GearJetpack { get; set; } = string.Empty;

    /// <summary>#4581: the robot was knocked out and its crate is on the way — a bug report says so. Additive.</summary>
    public bool KnockedOut { get; set; }
    public string Temperament { get; set; } = "Passive";
    public string Habitat { get; set; } = "Land";

    // Parametric appearance for the menu portrait (mirrors NetCreature's renderer inputs).
    public float Size { get; set; } = 1f;
    public int Legs { get; set; } = 4;
    public bool HasWings { get; set; }
    public bool HasTail { get; set; }
    public int BodySegments { get; set; } = 1;
    public int ColorRgb { get; set; } = 0xFFFFFF;
    public int BellyRgb { get; set; } = 0xFFFFFF;
    public bool Glows { get; set; }
    public int Eyes { get; set; } = 2;
    public int EyeRgb { get; set; } // #2069: the iris colour, 0 = classic (additive)
    public int Horns { get; set; }
    public bool HasCrest { get; set; }
    public int Tentacles { get; set; }
    public bool EyeStalks { get; set; }
    public bool HasGasSac { get; set; }
    public bool HasFins { get; set; }
    public string BodyPlan { get; set; } = "Standard"; // #637/#638 — the portrait renders the real plan
    public int NeckLength { get; set; }
    public bool HasTrunk { get; set; }
    public string HeadShape { get; set; } = "Box"; // #2009 — the portrait shows the pyramid an arachnid companion wears
    public int Arms { get; set; }                   // #2081 — a biped companion keeps its arms and its big head
    public float HeadRatio { get; set; } = 1f;
    public string EarStyle { get; set; } = "None";  // #3325 — a Schuppenhund companion keeps its ears, muzzle, claws and teeth
    public float SnoutLength { get; set; }
    public bool HasClaws { get; set; }
    public bool HasTeeth { get; set; }
    public string BeakStyle { get; set; } = "None"; // #3974 — a tamed bird keeps its beak (and a chicken its comb)
    public float BeakLength { get; set; }
    public int BeakRgb { get; set; }
    public bool HasComb { get; set; }
    public bool TailFluke { get; set; }             // #3975 — a dolphin keeps its fluke
    public int Heads { get; set; } = 1;     // #1780-#1782 (generation 6) — the portrait shows every head, wing pair and fin pair
    public int WingPairs { get; set; } = 1;
    public int FinPairs { get; set; } = 1;
}

/// <summary>Server → client: the player's full companion roster (for the Companions menu tab).</summary>
public sealed class CompanionList
{
    public NetCompanion[] Companions { get; set; } = System.Array.Empty<NetCompanion>();
}
