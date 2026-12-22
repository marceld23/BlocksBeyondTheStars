// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// What a body part does (#4531): bionics (grown) and cyberware (built) improve what the body already can, they never add
/// an ability. An item with this block sits in one of the six body places (<see cref="State.EquipSlots.IsBody"/>) and
/// works only while it is installed there. Every number is a share (0.25 = 25 %) unless it says otherwise; the formulas
/// and the caps are in <see cref="State.BodyUpgrades"/>.
/// </summary>
public sealed class BodyPartDefinition
{
    /// <summary><see cref="Kind"/> of a grown part.</summary>
    public const string Bionic = "bionic";

    /// <summary><see cref="Kind"/> of a built part.</summary>
    public const string Cyber = "cyber";

    /// <summary>"bionic" or "cyber" — the badge on the card; both follow the same rules.</summary>
    public string Kind { get; set; } = Bionic;

    /// <summary>1 or 2.</summary>
    public int Tier { get; set; } = 1;

    /// <summary>The share of the heat the suit lets through that the body keeps out.</summary>
    public float Heat { get; set; }

    /// <summary>The share of the cold the suit lets through that the body keeps out.</summary>
    public float Cold { get; set; }

    /// <summary>The share of the air the body does not use.</summary>
    public float Air { get; set; }

    /// <summary>The share of the damage from corrosive air, toxic water and poisonous food the body keeps out.</summary>
    public float Toxin { get; set; }

    /// <summary>Night sight strength, 0..1.</summary>
    public float NightSight { get; set; }

    /// <summary>How much further away the player on foot finds a place for the map (#4540).</summary>
    public float Sight { get; set; }

    /// <summary>The strongest binocular step, as a magnification (8 = ×8); 0 = the binoculars' own.</summary>
    public float Zoom { get; set; }

    /// <summary>Metres the worn radar scanner reaches; 0 = the scanner's own.</summary>
    public float RadarRange { get; set; }

    /// <summary>The share a weapon's or the fist's cooldown is shorter.</summary>
    public float Reflex { get; set; }

    /// <summary>How much harder a melee hit is.</summary>
    public float Melee { get; set; }

    /// <summary>How much faster the player digs: the hits come sooner (#4542).</summary>
    public float Mining { get; set; }

    /// <summary>How much longer the stamina lasts at a sprint or on a wall.</summary>
    public float Sprint { get; set; }
}
