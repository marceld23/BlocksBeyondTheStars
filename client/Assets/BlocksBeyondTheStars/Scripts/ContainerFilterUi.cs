// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.State;
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Per-crate stash filter (#1032): press E at a storage crate to pick which items belong in it — a
    /// dedicated ore crate, a food crate, and a bulk H-stash sorts itself. The panel offers the crate's
    /// current whitelist plus everything stashable the player carries; clicking toggles an item, Save sends
    /// one <c>SetContainerFilterIntent</c>, "allow everything" clears the filter. Nothing selected means no
    /// filter (today's behaviour). The server re-validates every key — this panel is a convenience, not the
    /// rule. Modal like <see cref="BeaconLabelUi"/>: control freeze + cursor release via the arbiter (#413).
    /// </summary>
    public sealed class ContainerFilterUi : UiPanel
    {
        // The 6×4 grid shows at most 24 entries (server cap is 32): current whitelist first, then the
        // player's carried stashables — with a full backpack of distinct materials the tail may not fit,
        // which is acceptable for a sorting UI (walk over with the items you want to dedicate the crate to).
        private const int Cols = 6;
        private const int MaxShown = 24;

        private string _containerId = string.Empty;
        private readonly List<string> _candidates = new List<string>();
        private readonly HashSet<string> _selected = new HashSet<string>();

        protected override string CanvasName => "ContainerFilterUi";

        protected override int CanvasSortingOrder => 58; // above the HUD/chat, below the world map (60) — same shelf as BeaconLabelUi

        protected override void OnDestroy()
        {
            Close();
            base.OnDestroy();
        }

        /// <summary>True while the panel is open (gameplay hotkeys stand down).</summary>
        public override bool IsOpen => IsBuilt;

        /// <summary>Opens the filter panel for a crate: its current whitelist pre-selected, the player's
        /// stashable items offered on top.</summary>
        public void Open(string containerId, string[] currentFilter)
        {
            if (IsOpen || Game == null)
            {
                return;
            }

            _containerId = containerId;
            _selected.Clear();
            _candidates.Clear();

            foreach (var key in currentFilter ?? System.Array.Empty<string>())
            {
                string baseKey = ItemKey.Base(key);
                if (baseKey.Length > 0 && !_candidates.Contains(baseKey))
                {
                    _candidates.Add(baseKey);
                    _selected.Add(baseKey);
                }
            }

            // Everything stashable in the backpack (same category rule the server stashes by: materials,
            // components AND building blocks — a stone/glass crate was impossible to set up while the picker
            // silently dropped every block item, #1562).
            foreach (var s in Game.Personal)
            {
                string baseKey = ItemKey.Base(s.Item);
                if (baseKey.Length > 0 && !_candidates.Contains(baseKey)
                    && Game.Content?.GetItem(baseKey)?.Category is Shared.Definitions.ItemCategory.Material or Shared.Definitions.ItemCategory.Component or Shared.Definitions.ItemCategory.Block)
                {
                    _candidates.Add(baseKey);
                }
            }

            CreateCanvasNow(); // pad: stick walks the grid, A toggles (#940)
            SetMenuOwned(true); // freezes player control + frees the cursor via the arbiter (#413)
            Build();
            PlayOpenEffect(); // #2302: the open effect — only here; a toggle's Rebuild() comes back without it
        }

        private void Update()
        {
            // #2303: the menu verb — Escape or pad B, like the bio lab and the crystal device panel (a pad had only the
            // Close button).
            if (IsOpen && CancelPressed(skipOpenFrame: false))
            {
                ConsumeMenuInput(); // this Esc is consumed — don't also pop the quit prompt (#413 N1)
                Close();
            }
        }

        private void Close()
        {
            if (IsBuilt)
            {
                DestroyCanvas();
                SetMenuOwned(false);
            }

            _containerId = string.Empty;
            _candidates.Clear();
            _selected.Clear();
        }

        private void Build()
        {
            var panel = AddModal(460f, 100f, 1000f, 880f);

            var head = UiKit.AddText(panel, 32f, 28f, 900f, 40f, L("ui.container_filter.title"), 26, UiKit.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.AddOutline(head);
            // #2502: "when you press {key:DepositToCrate}" — the bound key, the pad's Actions list, the tablet's ACT.
            UiKit.AddText(panel, 32f, 76f, 936f, 48f, HudUi.ExpandKeyTokens(Game.Localizer, L("ui.container_filter.hint")), 17, UiKit.CyanDim, TextAnchor.UpperLeft).horizontalOverflow = HorizontalWrapMode.Wrap;

            const float cell = 132f, pitch = 156f, x0 = 32f, y0 = 140f;
            int shown = Mathf.Min(_candidates.Count, MaxShown);
            for (int k = 0; k < shown; k++)
            {
                string item = _candidates[k];
                float x = x0 + (k % Cols) * pitch;
                float y = y0 + (k / Cols) * pitch;

                var b = UiKit.AddButton(panel, x, y, cell, cell, string.Empty, () =>
                {
                    if (!_selected.Add(item))
                    {
                        _selected.Remove(item);
                    }

                    Rebuild();
                });
                if (_selected.Contains(item))
                {
                    var img = b.GetComponent<Image>();
                    if (img != null)
                    {
                        img.color = UiKit.Cyan; // "this belongs in the crate"
                    }
                }

                AddItemIcon(b.transform, 10f, 10f, cell - 20f, item);
                var name = UiKit.AddText(b.transform, 4f, cell - 24f, cell - 8f, 20f, ShortName(item), 12, UiKit.TextCol, TextAnchor.MiddleCenter, FontStyle.Bold);
                UiKit.AddOutline(name);
            }

            if (_candidates.Count == 0)
            {
                UiKit.AddText(panel, 32f, y0 + 40f, 936f, 60f, L("ui.container_filter.empty"), 20, UiKit.TextCol, TextAnchor.MiddleCenter);
            }

            // #3662: Save is the one primary action, Cancel steps back quietly (the arrow, as the other dialogs' Cancel).
            UiKit.AddTierButton(panel, 32f, 802f, 300f, 48f, L("ui.container_filter.save"), () =>
            {
                Game.Network?.SendSetContainerFilter(_containerId, _selected.ToArray());
                Close();
            }, ButtonTier.Primary);
            UiKit.AddTierButton(panel, 350f, 802f, 300f, 48f, L("ui.container_filter.allow_all"), () =>
            {
                Game.Network?.SendSetContainerFilter(_containerId, System.Array.Empty<string>());
                Close();
            }, ButtonTier.Secondary);
            UiKit.AddTierButton(panel, 748f, 802f, 220f, 48f, L("ui.container_filter.cancel"), () =>
            {
                Game?.MarkMenuInputHandled();
                Close();
            }, ButtonTier.Quiet, "btn_back");
        }

        private void Rebuild()
        {
            foreach (Transform child in Canvas.transform)
            {
                Destroy(child.gameObject);
            }

            Build();
        }

        /// <summary>The same icon resolution the hotbar uses (atlas tile for block items, generated icon
        /// otherwise). Filter entries are base keys, so no dyed/shaped/painted branches are needed here.</summary>
        private void AddItemIcon(Transform parent, float x, float y, float size, string item)
        {
            var go = new GameObject("ItemIcon", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            UiKit.Place(go, x, y, size, size);
            var raw = go.AddComponent<RawImage>();
            raw.raycastTarget = false;

            var blockDef = Game.Content?.GetBlock(item);
            if (blockDef == null && Game.Content?.GetItem(item)?.PlacesBlock is string pb && pb.Length > 0)
            {
                blockDef = Game.Content?.GetBlock(pb);
            }

            if (blockDef != null && Game.Atlas != null)
            {
                BlockCubeIcon.Apply(raw, Game.Atlas, blockDef.NumericId.Value); // a block whose faces differ is a cube (#2744)
            }
            else
            {
                Texture2D itemTex = IconResolver.ItemTexture(item);
                var kind = Game.Content?.GetItem(item)?.Tool?.Kind ?? BlocksBeyondTheStars.Shared.Definitions.ToolKind.None;
                raw.texture = itemTex != null ? itemTex : IconFactory.ForItem(item, kind);
            }

            raw.color = IconResolver.Tint(item, Game);
        }

        private string ShortName(string item)
        {
            string name = BlocksBeyondTheStars.Shared.Localization.ItemNames.Display(Game.Localizer, item, null, seed => Game.Bio.SpeciesName(seed), Game.Network?.DoorLocks.NameOf);
            return name.Length > 12 ? name.Substring(0, 11) + "…" : name;
        }
    }
}
