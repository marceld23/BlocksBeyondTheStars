// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Bio;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Shared.State;

/// <summary>What the installed body parts add up to (#4532). The default value is a body without any part.</summary>
public readonly struct BodyStats
{
    public BodyStats(float heat, float cold, float air, float toxin, float nightSight, float sight, float zoom, float radarRange, float reflex,
        float melee, float mining, float sprint)
    {
        Heat = heat;
        Cold = cold;
        Air = air;
        Toxin = toxin;
        NightSight = nightSight;
        Sight = sight;
        Zoom = zoom;
        RadarRange = radarRange;
        Reflex = reflex;
        Melee = melee;
        Mining = mining;
        Sprint = sprint;
    }

    public float Heat { get; }

    public float Cold { get; }

    public float Air { get; }

    public float Toxin { get; }

    public float NightSight { get; }

    public float Sight { get; }

    public float Zoom { get; }

    public float RadarRange { get; }

    public float Reflex { get; }

    public float Melee { get; }

    public float Mining { get; }

    public float Sprint { get; }

    /// <summary>These stats with one part more. Shares never add up: the better value of each counts.</summary>
    public BodyStats With(BodyPartDefinition part) => new(
        Best(Heat, part.Heat), Best(Cold, part.Cold), Best(Air, part.Air), Best(Toxin, part.Toxin), Best(NightSight, part.NightSight),
        Best(Sight, part.Sight), Math.Max(Zoom, part.Zoom), Math.Max(RadarRange, part.RadarRange), Best(Reflex, part.Reflex), Best(Melee, part.Melee),
        Best(Mining, part.Mining), Best(Sprint, part.Sprint));

    private static float Best(float have, float add) => Math.Max(have, Math.Min(1f, add));
}

/// <summary>
/// Bionics and cyberware (#4531): the formulas and the caps, one set for both sides — the pattern of
/// <see cref="SuitEquipment"/> and <see cref="PlayerEffects"/>. The server applies them, the client shows the same
/// numbers and paces its own swings and sprint with them.
/// <para>The body acts on what the suit lets through — <c>arrives = hazard × (1 − suit) × (1 − body)</c>. Added to the
/// suit's value a skin would be worth next to nothing beside the climate module (85 % of a possible 90 %), and nothing
/// here ever makes a hazard free.</para>
/// </summary>
public static class BodyUpgrades
{
    /// <summary>The blueprint that opens the bionics branch.</summary>
    public const string BaseBlueprint = "bionics";

    /// <summary>The blueprint whose research makes the "Body" page appear in the inventory: one step before the branch.</summary>
    public const string PageBlueprint = "clone_tank";

    /// <summary>The word in the server's list of stations in reach that says "body parts can be changed here".</summary>
    public const string ChangePlace = "body";

    /// <summary>The ship module a part can be changed at.</summary>
    public const string ShipModule = "medbay";

    /// <summary>With a preparation on top the air use never drops below this share.</summary>
    public const float MinOxygenDrain = 0.45f;

    /// <summary>With a preparation on top a cooldown never drops below this share.</summary>
    public const float MinCooldown = 0.65f;

    /// <summary>Body and preparation together make a hit or a tool at most this much stronger.</summary>
    public const float MaxStrength = 0.4f;

    /// <summary>How near (blocks) a player on foot finds a landmark or a ruin of an old civilization without cyber eyes: the
    /// distance the Body page shows.</summary>
    public const int PlaceFindRange = 80;

    /// <summary>The six places, in the order the page shows them.</summary>
    public static readonly IReadOnlyList<EquipSlot> Places = new[]
    {
        EquipSlot.Eyes, EquipSlot.Breathing, EquipSlot.Nerves, EquipSlot.Skin, EquipSlot.Muscles, EquipSlot.BodyLegs,
    };

    /// <summary>What the parts installed in <paramref name="equipment"/> add up to. Reads the six body places only.</summary>
    public static BodyStats Of(Inventory equipment, Func<string, ItemDefinition?> lookup)
    {
        var stats = default(BodyStats);
        for (int slot = EquipSlots.FirstBody; slot < EquipSlots.Count && slot < equipment.SlotCount; slot++)
        {
            if (equipment.Slots[slot] is { IsEmpty: false } stack && lookup(ItemKey.Base(stack.Item))?.Body is { } part)
            {
                stats = stats.With(part);
            }
        }

        return stats;
    }

    /// <summary>What a set of installed parts adds up to, by item key — the client's snapshot and "what if" of the page.</summary>
    public static BodyStats Of(IEnumerable<string?> installed, Func<string, ItemDefinition?> lookup)
    {
        var stats = default(BodyStats);
        foreach (var key in installed)
        {
            if (!string.IsNullOrEmpty(key) && lookup(ItemKey.Base(key!))?.Body is { } part)
            {
                stats = stats.With(part);
            }
        }

        return stats;
    }

    /// <summary>The share of heat or cold that gets past the body.</summary>
    public static float ThermalPass(in BodyStats body, bool hot) => 1f - (hot ? body.Heat : body.Cold);

    /// <summary>The share of the damage from corrosive air, toxic water and poisonous food that gets past the body.</summary>
    public static float ToxinPass(in BodyStats body) => 1f - body.Toxin;

    /// <summary>Air use: the preparation's factor times the body's and the suit's (#4930: <see cref="AquarisSuitRules.AirUse"/>
    /// under water), never below <see cref="MinOxygenDrain"/>.</summary>
    public static float OxygenDrainFactor(IReadOnlyList<ActiveEffect>? effects, in BodyStats body, float suit = 1f)
        => Math.Max(MinOxygenDrain, PlayerEffects.OxygenDrainFactor(effects) * (1f - body.Air) * suit);

    /// <summary>Cooldown of weapons and fists: the preparation's factor times the body's, never below
    /// <see cref="MinCooldown"/>.</summary>
    public static float CooldownFactor(IReadOnlyList<ActiveEffect>? effects, in BodyStats body)
        => Math.Max(MinCooldown, PlayerEffects.CooldownFactor(effects) * (1f - body.Reflex));

    /// <summary>Strength of a melee hit.</summary>
    public static float MeleeFactor(IReadOnlyList<ActiveEffect>? effects, in BodyStats body)
        => Together(PlayerEffects.MeleeFactor(effects), body.Melee);

    /// <summary>How much faster the player digs. It makes the hits come sooner (<see cref="DigPaceFactor"/>), not stronger.</summary>
    public static float MiningFactor(IReadOnlyList<ActiveEffect>? effects, in BodyStats body)
        => Together(PlayerEffects.MiningFactor(effects), body.Mining);

    /// <summary>The time between two digging hits, as a share of the plain one (#4542). A block takes WHOLE hits — hardness
    /// divided by the tool's power, rounded up —, so a tenth more power saved a hit on hardly any block; a shorter pause
    /// makes every block break that much sooner. The client keeps the rhythm, as it always did.</summary>
    public static float DigPaceFactor(IReadOnlyList<ActiveEffect>? effects, in BodyStats body) => 1f / MiningFactor(effects, body);

    private static float Together(float preparation, float body) => Math.Min(1f + MaxStrength, preparation + body);

    /// <summary>What a hit on another PLAYER is worth: without the muscles, and with the reflexes' shorter cooldown taken
    /// out of the damage. The cooldown itself stays the same for every target — the client paces its swings before it
    /// knows what they hit, and a server with another rhythm would drop swings the game showed (#4526).</summary>
    public static float DuelMeleeFactor(IReadOnlyList<ActiveEffect>? effects, in BodyStats body)
        => PlayerEffects.MeleeFactor(effects) * DuelPace(effects, body);

    /// <summary>The share of a hit that is left when a faster rhythm must bring no advantage (1 without a booster).</summary>
    public static float DuelPace(IReadOnlyList<ActiveEffect>? effects, in BodyStats body)
        => CooldownFactor(effects, body) / Math.Max(MinCooldown, PlayerEffects.CooldownFactor(effects));

    /// <summary>Night sight: the stronger of the preparation (or the lamp) and the eyes, never a sum.</summary>
    public static float NightSight(float effect, in BodyStats body) => Math.Max(effect, body.NightSight);

    /// <summary>How far off a player on foot finds a place that others find from <paramref name="range"/> blocks (#4540).</summary>
    public static float SightRange(float range, in BodyStats body) => range * (1f + body.Sight);

    /// <summary>How fast a sprint or a climb spends the stamina (1 = without cyber legs).</summary>
    public static float StaminaDrainFactor(in BodyStats body) => 1f / (1f + body.Sprint);

    /// <summary>How much longer the worn thermal liner makes the timer of an extreme planet last: I ×1.25, II ×1.5,
    /// III ×2.</summary>
    public static float ExposureGearFactor(float insulation)
        => insulation >= 0.84f ? 2f : insulation >= 0.64f ? 1.5f : insulation >= 0.39f ? 1.25f : 1f;

    /// <summary>How much longer the body makes that timer last.</summary>
    public static float ExposureBodyFactor(in BodyStats body, bool hot) => 1f / Math.Max(0.1f, ThermalPass(body, hot));
}
