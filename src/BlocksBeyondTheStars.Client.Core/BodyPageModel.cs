// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>How far a part of the Body page is: what its button does next follows from it.</summary>
    public enum BodyPartState
    {
        Installed,
        InBackpack,
        InCargo,
        NotBuilt,
        BlueprintMissing,
    }

    /// <summary>How a readout value of the Body page is written.</summary>
    public enum BodyValueFormat
    {
        Percent,
        Minutes,
        Seconds,
        Times,
        Metres,
    }

    /// <summary>One line of the Body page's readout: what the body gives in one thing.</summary>
    public readonly struct BodyReadoutRow
    {
        public BodyReadoutRow(string labelKey, BodyValueFormat format, float before, float after)
        {
            LabelKey = labelKey;
            Format = format;
            Before = before;
            After = after;
        }

        public string LabelKey { get; }

        public BodyValueFormat Format { get; }

        public float Before { get; }

        public float After { get; }

        public bool Changes => Math.Abs(After - Before) > 0.001f;
    }

    /// <summary>
    /// The rules of the Inventory's "Body" page (#4535), Unity-free so they run in the headless client tests: when the page
    /// shows, which parts a place offers, how far each one is, and the readout with the shared formulas
    /// (<see cref="BodyUpgrades"/>) — before and after, in minutes, seconds and metres where the value is known.
    /// </summary>
    public static class BodyPageModel
    {
        /// <summary>The binoculars' strongest step and the radar scanner's reach without cyber eyes.</summary>
        public const float BaseZoom = 6f, BaseRadar = 64f;

        /// <summary>The weapon the readout's "ready again" line speaks of.</summary>
        public const string ReadoutWeapon = "machete";

        /// <summary>The page shows once the clone tank is researched — a new player sees nothing extra —, in free building,
        /// and to anyone who already has a part.</summary>
        public static bool Shown(ICollection<string> researched, bool freeBuilding, IEnumerable<string> ownedItems, GameContent content)
            => freeBuilding || researched.Contains(BodyUpgrades.PageBlueprint) || researched.Contains(BodyUpgrades.BaseBlueprint)
               || ownedItems.Any(i => IsPart(content, i));

        /// <summary>Whether the page is of use: its top line then says whether parts can be changed here, else which blueprint is
        /// missing. A bought part (#4619) needs no research, so whoever has one reads about the place.</summary>
        public static bool Usable(bool blueprintKnown, IEnumerable<string> ownedItems, GameContent content)
            => blueprintKnown || ownedItems.Any(i => IsPart(content, i));

        /// <summary>Whether one of the reported places in reach is a CRAFTING station: "body parts can be changed here" travels in
        /// the same list and lights no crafting tab.</summary>
        public static bool CraftingStationInReach(IEnumerable<string> available) => available.Any(s => s != BodyUpgrades.ChangePlace);

        public static bool IsPart(GameContent? content, string? item)
            => !string.IsNullOrEmpty(item) && content?.GetItem(ItemKey.Base(item!))?.Body != null;

        /// <summary>The parts a place can take, the first tier first.</summary>
        public static IReadOnlyList<ItemDefinition> OptionsFor(GameContent content, EquipSlot place)
            => content.Items.Values.Where(i => i.Body != null && EquipSlots.Parse(i.EquipSlot) == place)
                .OrderBy(i => i.Body!.Tier).ThenBy(i => i.Key, StringComparer.Ordinal).ToList();

        /// <summary>How far a part is, the nearest step first.</summary>
        public static BodyPartState StateOf(bool installed, bool inBackpack, bool inCargo, bool blueprintKnown)
            => installed ? BodyPartState.Installed
                : inBackpack ? BodyPartState.InBackpack
                : inCargo ? BodyPartState.InCargo
                : blueprintKnown ? BodyPartState.NotBuilt
                : BodyPartState.BlueprintMissing;

        /// <summary>The part the page picks by itself for a place: the installed one, else one that lies ready, else the first.</summary>
        public static string DefaultOption(IReadOnlyList<ItemDefinition> options, Func<string, BodyPartState> stateOf)
            => options.Count == 0 ? string.Empty
                : (options.FirstOrDefault(o => stateOf(o.Key) == BodyPartState.Installed)
                   ?? options.FirstOrDefault(o => stateOf(o.Key) is BodyPartState.InBackpack or BodyPartState.InCargo)
                   ?? options[0]).Key;

        /// <summary>The readout: every line with its value under <paramref name="before"/> and under <paramref name="after"/>.
        /// The air line needs the world's rate (<paramref name="oxygenPerSecond"/>) and stays out where nobody breathes from
        /// the tank. Heat, cold and poison are shares of what the player withstands without parts: the minutes differ from
        /// world to world.</summary>
        public static IReadOnlyList<BodyReadoutRow> Readout(in BodyStats before, in BodyStats after, float oxygenMax, float oxygenPerSecond,
            float weaponCooldown)
        {
            var rows = new List<BodyReadoutRow>(12);
            if (oxygenPerSecond > 0f)
            {
                rows.Add(new BodyReadoutRow("ui.body.row.air", BodyValueFormat.Minutes,
                    oxygenMax / (oxygenPerSecond * BodyUpgrades.OxygenDrainFactor(null, before)),
                    oxygenMax / (oxygenPerSecond * BodyUpgrades.OxygenDrainFactor(null, after))));
            }

            rows.Add(Percent("heat", 1f / BodyUpgrades.ThermalPass(before, hot: true), 1f / BodyUpgrades.ThermalPass(after, hot: true)));
            rows.Add(Percent("cold", 1f / BodyUpgrades.ThermalPass(before, hot: false), 1f / BodyUpgrades.ThermalPass(after, hot: false)));
            rows.Add(Percent("toxin", 1f / BodyUpgrades.ToxinPass(before), 1f / BodyUpgrades.ToxinPass(after)));
            rows.Add(Percent("night", before.NightSight, after.NightSight));
            rows.Add(new BodyReadoutRow("ui.body.row.sight", BodyValueFormat.Metres, BodyUpgrades.SightRange(BodyUpgrades.PlaceFindRange, before),
                BodyUpgrades.SightRange(BodyUpgrades.PlaceFindRange, after)));
            rows.Add(new BodyReadoutRow("ui.body.row.zoom", BodyValueFormat.Times, Math.Max(BaseZoom, before.Zoom), Math.Max(BaseZoom, after.Zoom)));
            rows.Add(new BodyReadoutRow("ui.body.row.radar", BodyValueFormat.Metres, RadarRange(before), RadarRange(after)));
            rows.Add(new BodyReadoutRow("ui.body.row.reflex", BodyValueFormat.Seconds,
                weaponCooldown * BodyUpgrades.CooldownFactor(null, before), weaponCooldown * BodyUpgrades.CooldownFactor(null, after)));
            rows.Add(Percent("melee", BodyUpgrades.MeleeFactor(null, before), BodyUpgrades.MeleeFactor(null, after)));
            rows.Add(Percent("mining", BodyUpgrades.MiningFactor(null, before), BodyUpgrades.MiningFactor(null, after)));
            rows.Add(new BodyReadoutRow("ui.body.row.sprint", BodyValueFormat.Seconds,
                SprintState.SecondsFromFull / BodyUpgrades.StaminaDrainFactor(before), SprintState.SecondsFromFull / BodyUpgrades.StaminaDrainFactor(after)));
            return rows;
        }

        private static BodyReadoutRow Percent(string row, float before, float after)
            => new("ui.body.row." + row, BodyValueFormat.Percent, before, after);

        /// <summary>#4541: what a part needs besides itself and the player does not have — the binoculars for the stronger zoom, a
        /// worn radar scanner for its wider reach. Text keys, empty when nothing is missing.</summary>
        public static IReadOnlyList<string> MissingDevices(ItemDefinition? part, bool hasBinoculars, bool wearsRadar)
        {
            var missing = new List<string>(2);
            if (part?.Body is { Zoom: > 0f } && !hasBinoculars)
            {
                missing.Add("ui.body.need_binoculars");
            }

            if (part?.Body is { RadarRange: > 0f } && !wearsRadar)
            {
                missing.Add("ui.body.need_radar");
            }

            return missing;
        }

        /// <summary>How far the worn radar scanner reaches.</summary>
        public static float RadarRange(in BodyStats body) => Math.Max(BaseRadar, body.RadarRange);

        /// <summary>A readout value as text; <paramref name="tr"/> gives the localized unit.</summary>
        public static string Text(float value, BodyValueFormat format, Func<string, string> tr)
        {
            switch (format)
            {
                case BodyValueFormat.Minutes:
                    int s = (int)Math.Round(value);
                    return tr("ui.body.minutes").Replace("{value}", (s / 60) + ":" + (s % 60).ToString("00", CultureInfo.InvariantCulture));
                case BodyValueFormat.Seconds:
                    // Both decimal signs are read everywhere the game is played; the point keeps it one format.
                    return tr("ui.body.seconds").Replace("{value}", value.ToString("0.0#", CultureInfo.InvariantCulture));
                case BodyValueFormat.Times:
                    return value.ToString("0.#", CultureInfo.InvariantCulture) + "×";
                case BodyValueFormat.Metres:
                    return ((int)Math.Round(value)) + " m";
                default:
                    int percent = (int)Math.Round(value * 100f);
                    return percent == 0 ? tr("ui.body.none") : percent + " %";
            }
        }
    }
}
