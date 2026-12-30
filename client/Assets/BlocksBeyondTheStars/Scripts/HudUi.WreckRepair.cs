// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.World;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The wreck panel and the ship-repair panel of <see cref="HudUi"/> (right side; docs/developer/SHIP_REPAIR.md).
    /// </summary>
    public sealed partial class HudUi
    {
        private GameObject _wreckPanel, _shipRepairPanel;
        private TMP_Text _wreckName, _wreckProg, _wreckHint;
        private TMP_Text _shipRepairTitle, _shipRepairProg, _shipRepairHint;
        private Image _wreckBar, _shipRepairBar, _shipRepairTrack;
        private Button _wreckClaim, _shipRepairBtn;

        private void BuildWreck(Transform root)
        {
            // Wreck panel (right).
            _wreckPanel = Panel(root, W - 260f, 140, 250, 150).gameObject;
            _wreckName = UiText.Add(_wreckPanel.transform, 10, 26, 230, 18, string.Empty, 14, UiKit.TextCol, TextAnchor.MiddleLeft);
            UiText.Add(_wreckPanel.transform, 10, 6, 230, 18, Game?.Localizer?.Get("ui.hud.wreck") ?? "WRECK", 14, UiKit.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            _wreckBar = UiHolo.AddBar(_wreckPanel.transform, 10, 48, 230, 14, new Color(0.03f, 0.07f, 0.13f), UiKit.Cyan).Fill;
            _wreckProg = UiText.Add(_wreckPanel.transform, 12, 47, 226, 16, string.Empty, 12, UiKit.TextCol, TextAnchor.MiddleLeft);
            _wreckHint = UiText.Add(_wreckPanel.transform, 10, 68, 230, 50, string.Empty, 12, UiKit.CyanDim, TextAnchor.UpperLeft);
            UiText.Wrap(_wreckHint);
            _wreckClaim = UiKit.AddButton(_wreckPanel.transform, 10, 120, 230, 24, string.Empty, () => Game.Network?.SendClaimWreck());
        }

        private void BuildShipRepair(Transform root)
        {
            // Ship-repair panel (right, below the wreck panel) — the cockpit "Repair ship" action: buy hull
            // back + refill EVA-carved hull cells with one click, paid in metal (docs/developer/SHIP_REPAIR.md).
            _shipRepairPanel = Panel(root, W - 260f, 300, 250, 150).gameObject; // tall enough for the bench names + "short" line
            _shipRepairTitle = UiText.Add(_shipRepairPanel.transform, 10, 6, 230, 18, string.Empty, 14, UiKit.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            (_shipRepairTrack, _shipRepairBar) = UiHolo.AddBar(_shipRepairPanel.transform, 10, 30, 230, 14, new Color(0.03f, 0.07f, 0.13f), UiKit.Cyan);
            _shipRepairProg = UiText.Add(_shipRepairPanel.transform, 12, 29, 226, 16, string.Empty, 12, UiKit.TextCol, TextAnchor.MiddleLeft);
            _shipRepairHint = UiText.Add(_shipRepairPanel.transform, 10, 50, 230, 66, string.Empty, 12, UiKit.CyanDim, TextAnchor.UpperLeft);
            UiText.Wrap(_shipRepairHint);
            _shipRepairBtn = UiKit.AddButton(_shipRepairPanel.transform, 10, 120, 230, 24, string.Empty, () => Game.Network?.SendRepairShip("all"));
        }

        private void RefreshWreck(BlocksBeyondTheStars.Shared.Localization.Localizer loc)
        {
            var wreck = Game.Wreck;
            bool show = wreck != null;
            bool appeared = show && !_wreckPanel.activeSelf;
            if (_wreckPanel.activeSelf != show)
            {
                _wreckPanel.SetActive(show);
            }

            if (!show) return;
            StackContextCard(_wreckPanel, appeared); // #3668: a context card under the objectives, not over the clock
            _wreckName.text = wreck.WreckName;
            int done = wreck.Total - wreck.Remaining;
            UiHolo.SetBar(_wreckBar, wreck.Total > 0 ? done / (float)wreck.Total : 0f, 230f);
            _wreckProg.text = $"{loc.Get("ui.wreck.progress")}  {done}/{wreck.Total}";
            bool claim = wreck.Claimable;
            _wreckClaim.gameObject.SetActive(claim);
            if (claim)
            {
                var t = _wreckClaim.GetComponentInChildren<Text>();
                if (t != null) t.text = loc.Get("ui.action.claim");
            }

            // The hint: a Guardian wreck in space says how it is repaired out there (#4438), the planet's wreck how a breach
            // is repaired (#2502) — and both what the claim costs, where it costs something (#4433).
            string hint = !string.IsNullOrEmpty(wreck.WreckId) ? SpaceWreckHint(loc, wreck) : PlanetWreckHint(loc, wreck);
            _wreckHint.gameObject.SetActive(hint.Length > 0);
            _wreckHint.text = hint;
        }

        /// <summary>The planet wreck card's hint: while there are breaches left, how to repair one and which blocks are still
        /// needed ("press {key:RepairWreck}", #2502); and for a wreck that costs something to claim (#4433, a Guardian wreck)
        /// the price on a line of its own — all that is left above the Claim button once the wreck is repaired. Empty = none.</summary>
        private string PlanetWreckHint(BlocksBeyondTheStars.Shared.Localization.Localizer loc, WreckRepairStatus wreck)
        {
            string text = string.Empty;
            if (!wreck.Claimable)
            {
                string needs = string.Empty;
                if (!string.IsNullOrEmpty(wreck.Needs))
                {
                    var keys = wreck.Needs.Split(',');
                    for (int i = 0; i < keys.Length; i++)
                    {
                        keys[i] = loc.Get($"block.{keys[i]}.name");
                    }

                    needs = "  " + string.Join(", ", keys);
                }

                text = ExpandKeyTokens(loc, loc.Get("ui.wreck.repair_hint")) + needs;
            }

            if (!string.IsNullOrEmpty(wreck.Price))
            {
                string price = loc.Get("ui.wreck.price") + "  " + CountedNames(loc, wreck.Price, "item");
                text = text.Length > 0 ? text + "\n" + price : price;
            }

            return text;
        }

        /// <summary>#4438: the wreck card's hint for a wreck in space — the blocks still missing per kind ("Iron Wall ×3"), or
        /// once repaired the key that claims it — and the claim price on its own line.</summary>
        private string SpaceWreckHint(BlocksBeyondTheStars.Shared.Localization.Localizer loc, WreckRepairStatus wreck)
        {
            string text = wreck.Claimable
                ? ExpandKeyTokens(loc, loc.Get("ui.wreck.space_claim_hint"))
                : loc.Get("ui.wreck.space_repair_hint") + "  " + CountedNames(loc, string.IsNullOrEmpty(wreck.NeedCounts) ? wreck.Needs : wreck.NeedCounts, "block");
            if (!string.IsNullOrEmpty(wreck.Price))
            {
                text += "\n" + loc.Get("ui.wreck.price") + "  " + CountedNames(loc, wreck.Price, "item");
            }

            return text;
        }

        /// <summary>"key:count" pairs (or bare keys) as localized names with "×count", comma-separated. <paramref name="kind"/>
        /// is the name table tried first ("block" or "item"); the other one is the fallback.</summary>
        private static string CountedNames(BlocksBeyondTheStars.Shared.Localization.Localizer loc, string pairs, string kind)
        {
            if (string.IsNullOrEmpty(pairs))
            {
                return string.Empty;
            }

            string other = kind == "block" ? "item" : "block";
            var parts = pairs.Split(',');
            for (int i = 0; i < parts.Length; i++)
            {
                var kv = parts[i].Split(':');
                string name = loc.Has($"{kind}.{kv[0]}.name") ? loc.Get($"{kind}.{kv[0]}.name") : loc.Get($"{other}.{kv[0]}.name");
                parts[i] = kv.Length > 1 ? $"{name} ×{kv[1]}" : name;
            }

            return string.Join(", ", parts);
        }

        private void RefreshShipRepair(BlocksBeyondTheStars.Shared.Localization.Localizer loc)
        {
            var sr = Game.ShipRepair;
            // #2725: not while visiting a docked friend's ship — the panel is about OUR ship, and its "at the helm: R" would
            // point at the host's helm, which a guest cannot use. It returns with us.
            bool show = sr != null && sr.NeedsRepair && !Game.Visiting;
            bool appeared = show && !_shipRepairPanel.activeSelf;
            if (_shipRepairPanel.activeSelf != show)
            {
                _shipRepairPanel.SetActive(show);
            }

            if (!show) return;

            StackContextCard(_shipRepairPanel, appeared); // #3668: under the scan and wreck cards when they show
            _shipRepairTitle.text = loc.Get("ui.shiprepair.title");

            // #1313: a full hull with missing design cells used to sit under a FULL hull bar — a "repair" panel
            // that showed 100/100 and said nothing about what was wrong. Lead with the breach count in that
            // case; the hull bar and its numbers only appear while the hull itself is short.
            bool hullShort = sr.HullMax > 0f && sr.Hull < sr.HullMax;
            _shipRepairBar.gameObject.SetActive(hullShort);
            _shipRepairTrack.gameObject.SetActive(hullShort); // the empty track sat behind the breach text (#1368)
            _shipRepairProg.text = hullShort
                ? $"{loc.Get("ui.shiprepair.hull")}  {(int)sr.Hull}/{(int)sr.HullMax}"
                : MissingCellsText(loc, sr.MissingCells);
            if (hullShort)
            {
                UiHolo.SetBar(_shipRepairBar, sr.Hull / sr.HullMax, 230f);
            }

            string materials = RepairMaterialsText(loc, sr, hullShort);

            // How to trigger the repair from HERE. The panel used to say "press R at the cockpit" everywhere — in the
            // pilot seat (where R is the target lock), out on the pad and on a gamepad that left the player stuck
            // ("the button is unreachable", 2026-10-09). The button itself works on touch only: in play the cursor
            // stays locked (#413 arbiter) and the HUD never frees it, so everywhere else it is hidden and the key named.
            bool touch = InputMap.ActiveDevice == InputDeviceKind.Touch;
            string how;
            if (touch)
            {
                how = loc.Get("ui.shiprepair.how_touch");
            }
            else if (Game.SpaceViewActive && !Game.InEva)
            {
                how = loc.Get("ui.shiprepair.how_flight")
                    .Replace("{enter}", KeyPhrase(loc, InputAction.FlightEnterInterior))
                    .Replace("{key}", KeyPhrase(loc, InputAction.RepairWreck));
            }
            else
            {
                string where = Game.LoadingPlanetType == "ship_interior" ? "ui.shiprepair.how_helm" : "ui.shiprepair.how_foot";
                how = loc.Get(where).Replace("{key}", KeyPhrase(loc, InputAction.RepairWreck));
            }

            _shipRepairHint.text = how + materials;

            _shipRepairBtn.gameObject.SetActive(touch);
            var t = _shipRepairBtn.GetComponentInChildren<Text>();
            if (t != null) { t.text = loc.Get("ui.shiprepair.repair"); }
            _shipRepairBtn.interactable = sr.CanAfford;
        }

        /// <summary>"3 hull cells missing" — singular for one ("1 Hüllenzelle fehlt", #1368).</summary>
        private static string MissingCellsText(BlocksBeyondTheStars.Shared.Localization.Localizer loc, int cells)
            => string.Format(loc.Get(cells == 1 ? "ui.shiprepair.cells_missing_one" : "ui.shiprepair.cells_missing"), cells);

        /// <summary>The repair card's lines about material, each starting a new line: what the full repair needs (item:count
        /// pairs from the server), localized — and the bench each is made at. The panel alone once sent a pilot to a factory: it
        /// said "Eisenplatte ×10", the crafting list's first "Eisenplatte" card was the factory twin, so a factory looked required
        /// (2026-10-09). Where a repair costs nothing (#4850: Sandbox, creative) the server names no material and the card
        /// says nothing about cost.</summary>
        private string RepairMaterialsText(BlocksBeyondTheStars.Shared.Localization.Localizer loc, ShipRepairStatus sr, bool hullShort)
        {
            // The breach count already leads the panel when the hull is full — only repeat it while the top line is busy
            // showing hull numbers.
            bool nameCells = hullShort && sr.MissingCells > 0;
            if (string.IsNullOrEmpty(sr.Needs))
            {
                return nameCells ? "\n" + MissingCellsText(loc, sr.MissingCells) : string.Empty;
            }

            var parts = sr.Needs.Split(',');
            var benches = new string[parts.Length];
            bool oneBench = true;
            for (int i = 0; i < parts.Length; i++)
            {
                var kv = parts[i].Split(':');
                string name = loc.Get($"item.{kv[0]}.name");
                if (name.StartsWith("item.")) { name = loc.Get($"block.{kv[0]}.name"); } // fall back for raw block keys
                parts[i] = kv.Length > 1 ? $"{name} ×{kv[1]}" : name;
                benches[i] = RepairMaterialBench(kv[0], loc);
                oneBench &= benches[i] == benches[0];
            }

            oneBench &= benches[0].Length > 0; // one bench for everything: name it once
            for (int i = 0; i < parts.Length && !oneBench; i++)
            {
                if (benches[i].Length > 0) { parts[i] += " · " + benches[i]; }
            }

            string needs = string.Join(", ", parts) + (oneBench ? " · " + benches[0] : string.Empty);
            string cells = nameCells ? $"  ({sr.MissingCells} {loc.Get("ui.shiprepair.cells")})" : string.Empty;
            // #1561: say what is still short — the server computes CanAfford but the panel never showed it, so a
            // player with "Material vorhanden" (a hull-plating MODULE, no plates) saw a button that did nothing.
            string missing = sr.CanAfford ? string.Empty : "\n" + loc.Get("ui.shiprepair.missing");
            return "\n" + loc.Get("ui.shiprepair.needs") + "  " + needs + cells + missing;
        }

        /// <summary>A tap the touch layer's full-screen look pad caught first (its canvas lies above the HUD, so the HUD's own
        /// buttons never see a tap): presses the wreck card's Claim or the ship-repair card's Repair button when it lands on
        /// one. Returns whether it did.</summary>
        public bool TapAt(Vector2 screenPos) => TapButton(_wreckClaim, screenPos) || TapButton(_shipRepairBtn, screenPos);

        private bool TapButton(Button button, Vector2 screenPos)
        {
            if (button == null || !button.gameObject.activeInHierarchy || !button.interactable || _canvas == null || !_canvas.enabled
                || (_rootGroup != null && _rootGroup.alpha < 0.05f))
            {
                return false;
            }

            // Same camera the canvas's own GraphicRaycaster uses: none for an overlay, the visor HUD camera otherwise.
            var cam = _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;
            if (!RectTransformUtility.RectangleContainsScreenPoint((RectTransform)button.transform, screenPos, cam))
            {
                return false;
            }

            button.onClick.Invoke();
            return true;
        }

        /// <summary>How the player triggers an action on the active device, for a hint sentence: "press R" on the
        /// keyboard, "Actions (L3) → Repair (ship / wreck)" on a gamepad — the on-foot verbs have no pad button of
        /// their own and live in the Actions list (<see cref="ContextActionsUi"/>).</summary>
        private static string KeyPhrase(BlocksBeyondTheStars.Shared.Localization.Localizer loc, InputAction action)
            => InputMap.ActiveDevice == InputDeviceKind.Gamepad
                ? loc.Get("ui.shiprepair.key_pad")
                    .Replace("{glyph}", InputMap.Glyph(InputAction.ContextActions))
                    .Replace("{action}", loc.Get(InputMap.LabelKey(action)))
                : loc.Get("ui.shiprepair.key_press").Replace("{glyph}", InputMap.Glyph(action));

        /// <summary>The bench a repair material is made at, named as the crafting menu names stations ("Werkbank"):
        /// the station of the item's shallowest everyday recipe. Factory recipes don't count — a factory is a rare find.
        /// Empty for a raw item (mined, looted or bought) or a station without a name key.</summary>
        private string RepairMaterialBench(string itemKey, BlocksBeyondTheStars.Shared.Localization.Localizer loc)
        {
            var content = Game.Content;
            if (content == null)
            {
                return string.Empty;
            }

            BlocksBeyondTheStars.Shared.Definitions.RecipeDefinition best = null;
            int bestDepth = int.MaxValue;
            foreach (var r in content.Recipes.Values)
            {
                if (r.Station == BlocksBeyondTheStars.Shared.Definitions.CraftingStation.Factory)
                {
                    continue;
                }

                bool makesIt = false;
                foreach (var o in r.Outputs)
                {
                    if (o.Item == itemKey) { makesIt = true; break; }
                }

                if (!makesIt)
                {
                    continue;
                }

                int depth = content.MaxInputDepth(r.Inputs);
                if (depth < bestDepth)
                {
                    bestDepth = depth;
                    best = r;
                }
            }

            if (best == null)
            {
                return string.Empty;
            }

            string key = "ui.craft.station_" + best.Station.ToString().ToLowerInvariant();
            return loc.Has(key) ? loc.Get(key) : string.Empty;
        }
    }
}
