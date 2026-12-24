// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The Inventory's "Body" page of <see cref="CraftingTechShipUI"/> (#4535): bionics and cyberware in the body's six places.
    /// The list pane shows where parts can be changed, the figure with one card per place, and what the body gives; the detail
    /// pane shows the parts for the picked place, now and after, and ONE button — the next step. The rules are
    /// <see cref="BodyPageModel"/>, the numbers <see cref="BodyUpgrades"/>, and the server decides every change. The picked
    /// place and part live in <c>_selected</c> ("body:&lt;slot&gt;:&lt;item&gt;"), like every other page's selection.
    /// </summary>
    public sealed partial class CraftingTechShipUI
    {
        private const string BodyPick = "body:";
        private const float BodyCardW = 372f, BodyCardH = 148f, BodyCardPitch = 158f, BodyCardsTop = 58f, BodyRightX = 748f, BodyCx = 560f;

        private static readonly EquipSlot[] BodyLeft = { EquipSlot.Eyes, EquipSlot.Breathing, EquipSlot.Nerves };
        private static readonly EquipSlot[] BodyRight = { EquipSlot.Skin, EquipSlot.Muscles, EquipSlot.BodyLegs };

        /// <summary>The Inventory's pages (the sub-tab bar): Body only once it has something to say.</summary>
        private void AddInventoryCategories(List<(string, string, string)> list)
        {
            list.Add(("personal", L("ui.inventory.backpack"), "cat_inventory"));
            list.Add(("suit", L("ui.inventory.suit"), "cat_suit")); // the backpack filtered to suit gear + its effects (#1270/#1271)
            if (BodyPageShown())
            {
                list.Add(("body", L("ui.inventory.body"), "cat_medicine")); // #4535: bionics and cyberware
            }

            list.Add(("cargo", L("ui.cargo.title"), "cat_cargo"));
            list.Add(("samples", L("ui.inventory.samples"), "cat_samples")); // #2201: the sample case of the bio lab
            if (CatalogAvailable())
            {
                list.Add(("catalog", L("ui.inventory.catalog"), "cat_all")); // Sandbox: every item, nothing to craft (#1930)
            }
        }

        private bool BodyPageShown()
            => BodyPageModel.Shown(Game.UnlockedBlueprints, FreeCrafting(), BodyOwnedItems(), Game.Content);

        private IEnumerable<string> BodyOwnedItems() => Game.WornKeys().Concat(Game.Personal.Select(s => s.Item));

        /// <summary>Whether the server lets parts be changed here (a heal tank in reach, the medbay aboard, an implant shop) — or anywhere, building freely.</summary>
        private bool BodyChangeHere() => FreeCrafting() || Game.StationsAvailable.Contains(BodyUpgrades.ChangePlace);

        // ---------------- what is picked ----------------

        private EquipSlot BodyPlace()
        {
            var parts = _selected.Split(':');
            return parts.Length == 3 && _selected.StartsWith(BodyPick, System.StringComparison.Ordinal) && int.TryParse(parts[1], out int slot)
                   && EquipSlots.IsBody((EquipSlot)slot)
                ? (EquipSlot)slot
                : EquipSlot.Eyes;
        }

        private string BodyOption(EquipSlot place)
        {
            var options = BodyPageModel.OptionsFor(Game.Content, place);
            string picked = _selected.StartsWith(BodyPick, System.StringComparison.Ordinal) ? _selected.Substring(_selected.LastIndexOf(':') + 1) : string.Empty;
            return options.Any(o => o.Key == picked) ? picked : BodyPageModel.DefaultOption(options, k => BodyStateOf(k, place));
        }

        private void PickBody(EquipSlot place, string item)
        {
            _selected = BodyPick + (int)place + ":" + item;
            RebuildList();
            RebuildDetail();
        }

        private BodyPartState BodyStateOf(string item, EquipSlot place)
            => BodyPageModel.StateOf(Game.ItemInEquipSlot((int)place) == item, SlotOfItem(item, false) >= 0,
                AboardShipNow() && SlotOfItem(item, true) >= 0, FreeCrafting() || BlueprintOk(RecipeForItem(item)?.RequiredBlueprint));

        /// <summary>The stats of the body with <paramref name="item"/> in <paramref name="place"/> (empty = nothing there).</summary>
        private BodyStats BodyWith(EquipSlot place, string item)
            => BodyUpgrades.Of(BodyUpgrades.Places.Select(p => p == place ? item : Game.ItemInEquipSlot((int)p)), Game.Content.GetItem);

        // ---------------- the list pane ----------------

        private float BuildBodyPage()
        {
            AddBodyStatusLine();
            var place = BodyPlace();
            float figureTop = BodyCardsTop + 50f;
            for (int i = 0; i < BodyLeft.Length; i++)
            {
                float mid = BodyCardsTop + i * BodyCardPitch + BodyCardH / 2f;
                var (lx, ly) = BodyAnchor(BodyLeft[i]);
                var (rx, ry) = BodyAnchor(BodyRight[i]);
                AddDollLine(BodyCardW, mid, BodyCx + lx, figureTop + ly);
                AddDollLine(BodyRightX, mid, BodyCx + rx, figureTop + ry);
            }

            AddDollFigure(figureTop, BodyCx);
            for (int i = 0; i < BodyLeft.Length; i++)
            {
                AddBodyCard(0f, BodyCardsTop + i * BodyCardPitch, BodyLeft[i], place);
                AddBodyCard(BodyRightX, BodyCardsTop + i * BodyCardPitch, BodyRight[i], place);
            }

            return AddBodySummary(BodyCardsTop + BodyLeft.Length * BodyCardPitch + 4f);
        }

        /// <summary>Where a card's line meets the figure, relative to its centre line and its top.</summary>
        private static (float X, float Y) BodyAnchor(EquipSlot place) => place switch
        {
            EquipSlot.Eyes => (-24f, 39f),
            EquipSlot.Breathing => (-30f, 120f),
            EquipSlot.Nerves => (-30f, 200f),
            EquipSlot.Skin => (40f, 110f),
            EquipSlot.Muscles => (76f, 160f),
            _ => (27f, 290f), // the legs
        };

        /// <summary>The top line: whether parts can be changed here (as words, not only a colour), and how many places are filled.</summary>
        private void AddBodyStatusLine()
        {
            bool known = BodyPageModel.Usable(FreeCrafting() || BlueprintOk(BodyUpgrades.BaseBlueprint), BodyOwnedItems(), Game.Content);
            bool here = BodyChangeHere();
            UiKit.AddPanel(_listContent, 0f, 0f, CardW, 46f, UiKit.SlotIdle);
            string text = !known ? L("ui.body.locked").Replace("{blueprint}", L("blueprint." + BodyUpgrades.BaseBlueprint + ".name"))
                : L(here ? "ui.body.here" : "ui.body.away");
            var line = UiKit.AddText(_listContent, 14f, 0f, CardW - 260f, 46f, text, 18, known && here ? UiKit.Ok : UiKit.Warn, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.FitLabel(line, 11, 18);
            int filled = BodyUpgrades.Places.Count(p => !string.IsNullOrEmpty(Game.ItemInEquipSlot((int)p)));
            var count = UiKit.AddText(_listContent, CardW - 240f, 0f, 226f, 46f,
                L("ui.body.count").Replace("{n}", filled.ToString()).Replace("{max}", BodyUpgrades.Places.Count.ToString()), 18, UiKit.TextCol, TextAnchor.MiddleRight);
            UiKit.FitLabel(count, 11, 18);
        }

        /// <summary>One place as a card: its name, the part in it with its effect in a line, and bionics or cyberware as a word.</summary>
        private void AddBodyCard(float x, float y, EquipSlot place, EquipSlot picked)
        {
            string item = Game.ItemInEquipSlot((int)place);
            var def = string.IsNullOrEmpty(item) ? null : Game.Content.GetItem(item);
            var b = UiKit.AddButton(_listContent, x, y, BodyCardW, BodyCardH, string.Empty, () => PickBody(place, string.Empty));
            if (place == picked)
            {
                Highlight(b);
            }

            AddBodyPartIcon(b.transform, 14f, 40f, 68f, item, BodyPlaceIcon(place));
            var name = UiKit.AddText(b.transform, 14f, 6f, 190f, 28f, L(EquipSlots.LabelKey(place)), 18, UiKit.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.FitLabel(name, 11, 18);
            if (def?.Body != null)
            {
                var kind = UiKit.AddText(b.transform, 206f, 6f, 152f, 28f, L("ui.body.kind_" + def.Body.Kind), 15, UiKit.CyanDim, TextAnchor.MiddleRight);
                UiKit.FitLabel(kind, 10, 15);
            }

            var part = UiKit.AddText(b.transform, 96f, 40f, BodyCardW - 110f, 34f, def != null ? ItemName(item) : L("ui.body.free"), 21,
                def != null ? UiKit.TextCol : UiKit.CyanDim, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.FitLabel(part, 12, 21);
            bool waiting = def == null && BodyPageModel.OptionsFor(Game.Content, place).Any(o => SlotOfItem(o.Key, false) >= 0);
            var effect = UiKit.AddText(b.transform, 96f, 76f, BodyCardW - 110f, 62f,
                def != null ? BodyEffects(def) : L(waiting ? "ui.body.waiting" : "ui.body.none_yet"), 16, waiting ? UiKit.Ok : UiKit.CyanDim, TextAnchor.UpperLeft);
            effect.horizontalOverflow = HorizontalWrapMode.Wrap;
            UiKit.FitLabel(effect, 10, 16);
        }

        private void AddBodyPartIcon(Transform parent, float x, float y, float size, string item, string fallback)
        {
            var sprite = string.IsNullOrEmpty(item) ? null : IconResolver.Resolve(item, Game);
            if (sprite != null)
            {
                UiKit.AddIconSprite(parent, x, y, size, sprite, Color.white);
            }
            else
            {
                UiKit.AddIcon(parent, x, y, size, fallback);
            }
        }

        /// <summary>#4546: the place itself, not one of its parts — an eye is not only for the night, a skin not only for heat.</summary>
        private static string BodyPlaceIcon(EquipSlot place) => place switch
        {
            EquipSlot.Eyes => "bio_perception",
            EquipSlot.Breathing => "bio_lungs",
            EquipSlot.Nerves => "bio_brain",
            EquipSlot.Skin => "bio_climate",
            EquipSlot.Muscles => "bio_strength",
            _ => "bio_speed",
        };

        /// <summary>"What your body gives you": every line without parts and, where a part changes it, with them.</summary>
        private float AddBodySummary(float y)
        {
            UiKit.AddKicker(_listContent, 0f, y, CardW, L("ui.body.summary"));
            y += 30f;
            const int columns = 3;
            const float rowH = 30f;
            float colW = CardW / columns;
            var rows = BodyRows(default, Game.BodyStats);
            int perColumn = (rows.Count + columns - 1) / columns;
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                float x = i / perColumn * colW, ry = y + i % perColumn * rowH;
                AddBodyRow(_listContent, x, ry, colW - 24f, rowH, row);
            }

            return y + perColumn * rowH + 8f;
        }

        private IReadOnlyList<BodyReadoutRow> BodyRows(in BodyStats before, in BodyStats after)
            => BodyPageModel.Readout(before, after, Game.SuitOxygenMax, Game.Rules?.OxygenDrainPerSecond ?? 0f,
                Game.Content.GetItem(BodyPageModel.ReadoutWeapon)?.Tool?.CooldownSeconds ?? 1.5f);

        private void AddBodyRow(Transform parent, float x, float y, float w, float h, BodyReadoutRow row)
        {
            float labelW = w * 0.56f;
            var label = UiKit.AddText(parent, x, y, labelW, h, L(row.LabelKey), 16, UiKit.CyanDim, TextAnchor.MiddleLeft);
            UiKit.FitLabel(label, 10, 16);
            string before = BodyPageModel.Text(row.Before, row.Format, L);
            var value = UiKit.AddText(parent, x + labelW, y, w - labelW, h,
                row.Changes ? before + " → " + BodyPageModel.Text(row.After, row.Format, L) : before, 16,
                row.Changes ? UiKit.Ok : UiKit.TextCol, TextAnchor.MiddleRight, row.Changes ? FontStyle.Bold : FontStyle.Normal);
            UiKit.FitLabel(value, 10, 16);
        }

        // ---------------- the detail pane ----------------

        private float BuildBodyDetail()
        {
            var place = BodyPlace();
            string option = BodyOption(place);
            float y = 0f;
            var title = UiKit.AddText(_detail, 8f, y, 620f, 40f, L(EquipSlots.LabelKey(place)), 30, UiKit.TextCol, TextAnchor.UpperLeft, FontStyle.Bold);
            UiKit.FitLabel(title, 16, 30);
            y += 44f;
            UiKit.AddKicker(_detail, 8f, y, 612f, L("ui.body.choose"));
            y += 30f;
            foreach (var o in BodyPageModel.OptionsFor(Game.Content, place))
            {
                AddBodyOption(o, place, o.Key == option, y);
                y += 84f;
            }

            var def = Game.Content.GetItem(option);
            if (def == null)
            {
                return y;
            }

            y = AddDetailDescription(Desc($"item.{option}.desc"), y + 6f);
            var state = BodyStateOf(option, place);
            y = AddBodyComparison(place, state == BodyPartState.Installed ? string.Empty : option, y);
            foreach (string missing in BodyPageModel.MissingDevices(def, HasBinoculars(), Game.Wears("radar_scanner")))
            {
                y = AddWrappedDetailLine(L(missing), y + 4f, 26f, 17, UiKit.Warn); // #4541: it does nothing there without the device
            }

            return AddBodyAction(place, option, state, y + 8f);
        }

        private bool HasBinoculars() => SlotOfItem("binoculars", false) >= 0 || SlotOfItem("thermal_binoculars", false) >= 0;

        private void AddBodyOption(ItemDefinition def, EquipSlot place, bool picked, float y)
        {
            var b = UiKit.AddButton(_detail, 8f, y, 612f, 78f, string.Empty, () => PickBody(place, def.Key));
            if (picked)
            {
                Highlight(b);
            }

            AddBodyPartIcon(b.transform, 12f, 11f, 56f, def.Key, BodyPlaceIcon(place));
            var name = UiKit.AddText(b.transform, 80f, 6f, 320f, 34f, ItemName(def.Key), 20, UiKit.TextCol, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.FitLabel(name, 12, 20);
            var effect = UiKit.AddText(b.transform, 80f, 40f, 516f, 32f, BodyEffects(def), 16, UiKit.CyanDim, TextAnchor.MiddleLeft);
            UiKit.FitLabel(effect, 10, 16);
            var state = BodyStateOf(def.Key, place);
            var word = UiKit.AddText(b.transform, 404f, 6f, 192f, 34f, L(state switch
            {
                BodyPartState.Installed => "ui.body.state_installed",
                BodyPartState.InBackpack => "ui.body.state_backpack",
                BodyPartState.InCargo => "ui.cargo.title",
                BodyPartState.NotBuilt => "ui.body.state_make",
                _ => "ui.body.state_blueprint",
            }), 16, state is BodyPartState.NotBuilt or BodyPartState.BlueprintMissing ? UiKit.CyanDim : UiKit.Ok, TextAnchor.MiddleRight);
            UiKit.FitLabel(word, 10, 16);
        }

        /// <summary>Now and after the button's action: the lines it changes, better or worse.</summary>
        private float AddBodyComparison(EquipSlot place, string itemAfter, float y)
        {
            UiKit.AddKicker(_detail, 8f, y, 612f, L("ui.body.now") + " → " + L("ui.body.after"));
            y += 28f;
            var changed = BodyRows(Game.BodyStats, BodyWith(place, itemAfter)).Where(r => r.Changes).ToList();
            if (changed.Count == 0)
            {
                return AddWrappedDetailLine(L("ui.body.nothing_changes"), y, 26f, 17, UiKit.CyanDim);
            }

            foreach (var row in changed)
            {
                AddBodyRow(_detail, 8f, y, 612f, 28f, row);
                y += 28f;
            }

            return y;
        }

        /// <summary>The one button: the next step for the picked part, with the reason under it.</summary>
        private float AddBodyAction(EquipSlot place, string item, BodyPartState state, float y)
        {
            string worn = Game.ItemInEquipSlot((int)place);
            string blueprint = RecipeForItem(item)?.RequiredBlueprint ?? BodyUpgrades.BaseBlueprint;
            var (label, why, act) = state switch
            {
                BodyPartState.Installed => ("ui.body.remove", L("ui.body.why_remove"),
                    (System.Action)(() => Game.Network?.SendUnequipItem((int)place, -1))),
                BodyPartState.InBackpack or BodyPartState.InCargo => string.IsNullOrEmpty(worn)
                    ? ("ui.body.install", L("ui.body.why_install"), () => InstallBodyPart(place, item, state == BodyPartState.InCargo))
                    : ("ui.body.swap", L("ui.body.why_swap").Replace("{item}", ItemName(worn)), () => InstallBodyPart(place, item, state == BodyPartState.InCargo)),
                BodyPartState.NotBuilt => ("ui.body.to_recipe", L("ui.body.why_recipe"), () => JumpToItemRecipe(item)),
                _ => ("ui.body.to_blueprint", L("ui.body.why_blueprint").Replace("{blueprint}", L("blueprint." + blueprint + ".name")), () => JumpToBlueprint(blueprint)),
            };

            bool locked = state is not (BodyPartState.NotBuilt or BodyPartState.BlueprintMissing) && !BodyChangeHere();
            var b = UiKit.AddTierButton(_detail, 8f, y, 360f, 54f, L(label), act, ButtonTier.Primary);
            if (locked)
            {
                SetInteractable(b, false);
                why = L("ui.body.why_away");
            }

            return AddWrappedDetailLine(why, y + 62f, 26f, 17, locked ? UiKit.Warn : UiKit.CyanDim);
        }

        private void InstallBodyPart(EquipSlot place, string item, bool fromCargo)
        {
            int slot = SlotOfItem(item, fromCargo);
            if (slot < 0)
            {
                return;
            }

            Game.Network?.SendEquipItem(slot, (int)place, fromCargo);
            ClientAudio.Instance?.Cue("body_install");
        }

        // ---------------- body parts on the other pages ----------------

        /// <summary>A part's effects in a few words ("Oxygen use −25 %").</summary>
        private string BodyEffects(ItemDefinition def)
            => string.Join("  ·  ", Feel.GearCompare.BodyLines(def).Select(l => L(l.EffectKey).Replace("{value}", l.Value.ToString())));

        /// <summary>A body part in the backpack: instead of "Wear" the way to its place on the Body page.</summary>
        private float AddOpenBodyButton(string item, float y)
        {
            if (EquipSlots.Parse(Game.Content.GetItem(item)?.EquipSlot) is { } place)
            {
                UiKit.AddButton(_detail, 8f, y, 320f, 46f, L("ui.body.open_page"), () =>
                {
                    SelectInventoryPage("body");
                    PickBody(place, item);
                });
                y += 54f;
            }

            return y;
        }

        /// <summary>How many pieces of the SUIT are worn — the body's parts are not among them.</summary>
        private int WornSuitPieces()
            => Game.Equipment?.Count(s => s != null && s.Count > 0 && s.Slot < EquipSlots.FirstBody) ?? 0;
    }
}
