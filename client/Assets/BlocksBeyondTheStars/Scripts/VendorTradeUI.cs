// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// A dedicated vendor trade (barter) screen, opened with E at a settlement/station vendor (B22) instead of
    /// the full crafting menu. It lists the market exchanges (the <c>station:"market"</c> recipes — "give X →
    /// get Y") as trade cards; ones the player can't afford are greyed out, and clicking a tradeable one sends
    /// the existing <see cref="NetworkClient.SendCraft"/> intent (the server validates the vendor proximity +
    /// materials). The economy is pure barter — there's no currency. Refreshes on every inventory update.
    /// <para>#2626 / #2629: the screen is bound to the vendor the player chose (its NPC id): the title names that vendor,
    /// a header line says what it deals in (<c>ui.vendor.theme.&lt;theme&gt;</c>), its own goods come first and the
    /// themeless deals after them (<c>MarketStock.ListFor</c> — the server's own stock rule). While the vendor stands within
    /// the server's vendor reach (<see cref="VendorReach.StillServes"/>) the list stays, however it steps about; beyond it
    /// the list gives way to "Step closer to … to trade" and comes back when it returns. Before, every rebuild re-picked
    /// "the nearest vendor within 3.6", so a doctor who strolled a step away left a screen titled with his name listing
    /// only the iron ↔ titanium swaps.</para>
    /// </summary>
    public sealed partial class VendorTradeUI : MonoBehaviour
    {
        public GameBootstrap Game;
        public GameMenu Menu;

        private const float W = 1920f, H = 1080f;
        private const float PanelW = 1000f, PanelH = 660f;
        private const float RowH = 84f, RowsTop = 156f;

        // #4076: every ingredient is a line of its own with its picture in front (IconResolver — the item's icon, or the
        // block's in-game texture for ores and blocks). A row grows only when a side has three lines.
        private const float LineH = 25f, LineIcon = 22f, RowPad = 28f;
        private const float GiveX = 40f, ArrowX = 400f, GetX = 450f;
        private const float ButtonX = PanelW - 230f, ButtonW = 170f, ButtonH = 56f;
        private const float GiveTextW = ArrowX - 8f - (GiveX + LineIcon + 8f);
        // #4076: the get side ends before the Trade button — it used to run 80 px under it (490..850 against 770..940).
        private const float GetTextW = ButtonX - 12f - (GetX + LineIcon + 8f);
        private static readonly Color ShortCol = new Color(1f, 0.55f, 0.55f);

        /// <summary>Seconds between two looks at whether the bound vendor still serves the player.</summary>
        private const float ReachCheckInterval = 0.25f;

        private Canvas _canvas;
        private Transform _root;
        private Transform _rows;   // recipe cards live here; cleared + rebuilt
        private Text _title;
        private Text _subtitle;    // #2629: what the bound vendor deals in (the generic barter line at the ship's console)
        private Text _discount;    // #3292: the flower discount badge ("Flower discount: 25 % off"), empty without one
        private bool _built, _open, _subscribed;
        private int _openedFrame;

        private int _vendorId;                      // #2626: the vendor NPC this screen trades with (0 = the ship's console)
        private string _vendorTitle = string.Empty; // "Name · Role" as last seen (kept while the vendor is out of sight)
        private string _vendorName = string.Empty;  // the name the "step closer" line uses
        private bool _shownInReach;                 // the reach state the rows were last built for
        private long _shownDay;                     // the market day the rows were last built for (rotation, mixed stock)
        private float _nextReachCheck;

        public bool IsOpen => _open;

        /// <summary>Opens the screen bound to vendor NPC <paramref name="vendorId"/> (0 = the ship's trade console). Opened
        /// without one off the ship, it binds the vendor in reach, if any.</summary>
        public void Open(int vendorId = 0)
        {
            Build();
            Menu?.CloseFromUi();           // mutually exclusive with the crafting/Tab menu
            _machine = false;              // #4194: bound to a person (or the console), not a trade machine
            _vendorId = vendorId;
            if (_vendorId == 0 && Game != null && !Game.Aboard)
            {
                var nearest = Game.NearestTradingVendor();
                _vendorId = nearest != null ? nearest.Id : 0;
            }

            ShowScreen();
        }

        /// <summary>Shows the screen for the binding just set (a vendor, the console or a trade machine).</summary>
        private void ShowScreen()
        {
            _vendorTitle = string.Empty;
            _vendorName = string.Empty;
            _open = true;
            _openedFrame = Time.frameCount; // so the same E press that opened it doesn't close it this frame
            _canvas.enabled = true;
            _keysHint.gameObject.SetActive(InputMap.ActiveDevice == InputDeviceKind.KeyboardMouse); // "Esc — close": keys only
            Game?.SetMenuOwner(this, true); // the cursor arbiter frees/locks from the owner set (#413)
            Rebuild();
        }

        /// <summary>The "Esc — close" line — a keyboard hint, so only shown with a keyboard in hand (a pad has its hint
        /// strip, a tablet the Close button).</summary>
        private Text _keysHint;

        public void Close()
        {
            if (!_open)
            {
                return;
            }

            _open = false;
            if (_canvas != null)
            {
                _canvas.enabled = false;
            }

            Game?.SetMenuOwner(this, false); // arbiter re-locks only once NO other panel is open (#413)
        }

        private void Update()
        {
            if (!_subscribed && Game?.Network != null)
            {
                Game.Network.InventoryUpdated += OnInventory;
                Game.Network.WorldResetReceived += OnWorldReset;
                Game.Network.TraderDiscountReceived += OnDiscount;
                _subscribed = true;
            }

            // Close on Esc/Tab (not E — the same E press that opens it via the controller could otherwise toggle
            // it shut; the frame guard + the close button cover the rest). #3662: and on pad B (the menu verb, which the
            // pad's hint strip names "back") — the trade screen was the one panel B did not close.
            if (_open && Time.frameCount > _openedFrame
                && (InputMap.Down(InputAction.UiCancel) || Input.GetKeyDown(KeyCode.Tab)))
            {
                Game?.MarkMenuInputHandled(); // this Esc/Tab is consumed — no quit prompt / menu toggle on top (#413 N1)
                Close();
                return;
            }

            // #2626: the bound vendor stepped out of (or back into) the server's reach, or a new market day began — redo the
            // list. Looked at a few times a second, rebuilt only on a change.
            if (_open && Game != null && Time.unscaledTime >= _nextReachCheck)
            {
                _nextReachCheck = Time.unscaledTime + ReachCheckInterval;
                if (BoundVendorServes(out _) != _shownInReach || Game.MarketDay != _shownDay)
                {
                    Rebuild();
                }
            }
        }

        private void OnInventory(InventoryUpdate m)
        {
            if (_open)
            {
                Rebuild(); // a completed trade changed the inventory → refresh affordability + counts
            }
        }

        private void OnWorldReset(WorldReset m) => Close(); // travelling away from the vendor closes the screen

        /// <summary>#3292: the flower discount changed (gear put on or off, an ally walked up or away) — reprice the rows.</summary>
        private void OnDiscount(TraderDiscountInfo m)
        {
            if (_open)
            {
                Rebuild();
            }
        }

        /// <summary>#3292: the trader discount the server last pushed (0..1) — the rows are priced with it.</summary>
        private float Discount => Game?.Network != null ? Game.Network.TraderDiscount : 0f;

        /// <summary>#3292: the badge line — "Flower discount: 25 % off", naming the ally whose flowers give it.</summary>
        private string DiscountBadge()
        {
            var net = Game?.Network;
            if (net == null || net.TraderDiscountPercent <= 0)
            {
                return string.Empty;
            }

            string from = net.TraderDiscountFrom;
            string line = from.Length > 0 ? L("ui.vendor.discount_from").Replace("{name}", from) : L("ui.vendor.discount");
            return line.Replace("{0}", net.TraderDiscountPercent.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        private string L(string key) => Game?.Localizer?.Get(key) ?? key;

        /// <summary>The vendor this screen is bound to, if it is still around (null at the ship's console or once it left).</summary>
        private NetNpc BoundVendor() => _vendorId != 0 ? VendorReach.ById(Game.Npcs, _vendorId) : null;

        /// <summary>Whether the screen may list trades: at the ship's console always, else while the bound vendor stands
        /// within the server's vendor reach.</summary>
        private bool BoundVendorServes(out NetNpc vendor)
        {
            if (_machine)
            {
                vendor = null;
                return MachineServes(); // #4194–#4196 (VendorTradeUI.Machine.cs)
            }

            vendor = BoundVendor();
            if (_vendorId == 0)
            {
                return true;
            }

            var p = Game.PlayerPosition;
            return VendorReach.StillServes(vendor, p.x, p.y, p.z, Game.Circumference);
        }

        /// <summary>Display name for a (possibly composite) item key: base name via the base key, plus
        /// dyed/glowing and shape suffixes — so a market recipe over a modified item never renders a
        /// bracketed key like <c>[item.stone#t3f6fb0.name]</c>. Shape names follow the
        /// <c>ui.shape.&lt;BlockShape&gt;</c> key family (indices match <see cref="BlockShape"/>).</summary>
        private string ItemName(string item)
        {
            var (baseKey, tint, glow) = ItemKey.Parse(item);
            string name = L($"item.{baseKey}.name");
            if (glow != 0)
            {
                name += " · " + L("ui.color.glowing");
            }
            else if (tint != 0)
            {
                name += " · " + L("ui.color.dyed");
            }

            int shape = ItemKey.Shape(item);
            if (shape != 0)
            {
                name += " · " + L("ui.shape." + ((BlockShape)shape).ToString().ToLowerInvariant());
            }

            return name;
        }

        private void Build()
        {
            if (_built)
            {
                return;
            }

            _canvas = UiKit.CreateCanvas("VendorTradeUI");
            _canvas.sortingOrder = 60; // above the crafting menu (50)
            UiNav.Enable(_canvas.gameObject); // gamepad can drive the trade screen (inert on KB/mouse)

            // #3662: the dim backdrop is the standard modal scrim (the pad's focus stays inside it) and the panel is opaque —
            // the world shone through the trade rows. Everything hangs off the full-screen scrim, at the canvas's coordinates.
            _root = UiKit.AddModalDim(_canvas.transform, 0.72f).transform;

            float px = (W - PanelW) * 0.5f, py = (H - PanelH) * 0.5f;
            UiKit.AddDialogPanel(_root, px, py, PanelW, PanelH);

            _title = UiKit.AddText(_root, px + 40, py + 26, PanelW - 80, 40, string.Empty, 26, UiKit.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.AddOutline(_title);
            _subtitle = UiKit.AddText(_root, px + 40, py + 78, PanelW - 80, 26, L("ui.vendor.subtitle"), 18, UiKit.CyanDim, TextAnchor.MiddleLeft);
            UiKit.AddText(_root, px + 40, py + 116, 380, 22, L("ui.vendor.give"), 15, UiKit.TextCol, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.AddText(_root, px + GetX, py + 116, 320, 22, L("ui.vendor.get"), 15, UiKit.TextCol, TextAnchor.MiddleLeft, FontStyle.Bold);
            _discount = UiKit.AddText(_root, px + PanelW - 440, py + 116, 400, 22, string.Empty, 15, UiKit.Ok, TextAnchor.MiddleRight, FontStyle.Bold);

            // The rows live in a masked scroll viewport — a settlement can post more trades than the
            // fixed panel height fits (they used to clip past the panel bottom).
            var rowsGo = new GameObject("Rows", typeof(RectTransform));
            rowsGo.transform.SetParent(_root, false);
            UiKit.Place(rowsGo, px, py + RowsTop, PanelW, PanelH - RowsTop - 80);
            var scroll = rowsGo.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;
            rowsGo.AddComponent<RectMask2D>();

            var content = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>();
            content.SetParent(rowsGo.transform, false);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(0f, 1f);
            content.pivot = new Vector2(0f, 1f);
            content.sizeDelta = new Vector2(PanelW, PanelH - RowsTop - 80);
            content.anchoredPosition = Vector2.zero;
            scroll.content = content;
            scroll.viewport = (RectTransform)rowsGo.transform;
            UiKit.AddInlineScrollbar(scroll);
            _rows = content;

            _keysHint = UiKit.AddText(_root, px + 40, py + PanelH - 50, PanelW - 320, 26, L("ui.vendor.hint"), 14, UiKit.CyanDim, TextAnchor.MiddleLeft);
            UiKit.AddTierButton(_root, px + PanelW - 240, py + PanelH - 64, 200, 46, L("ui.action.close"), Close, ButtonTier.Quiet, "btn_close");

            _built = true;
        }

        private void Rebuild()
        {
            if (!_built || Game == null)
            {
                return;
            }

            for (int i = _rows.childCount - 1; i >= 0; i--)
            {
                Destroy(_rows.GetChild(i).gameObject);
            }

            // #2626: everything comes from the bound vendor — the name, the header line and the goods.
            bool inReach = BoundVendorServes(out var vendor);
            if (vendor != null)
            {
                string role = !string.IsNullOrEmpty(vendor.NameKey) ? L(vendor.NameKey) : string.Empty;
                _vendorTitle = VendorReach.Label(vendor.Name, role);
                _vendorName = !string.IsNullOrEmpty(vendor.Name) ? vendor.Name : role;
            }
            else if (_machine)
            {
                _vendorTitle = _vendorName = L(_machineNameKey); // #4194: the machine's own name
            }

            _title.text = _vendorTitle.Length > 0 ? _vendorTitle : L("ui.vendor.title");
            UiKit.FitLabelSingleLine(_title, PanelW - 80, 18, 26); // "Name, Profession" in every language stays on its row
            string headerKey = _machine ? VendorReach.ThemeHeaderKey(_machineTheme)
                : vendor != null ? VendorReach.ThemeHeaderKey(vendor.Theme) : string.Empty;
            _subtitle.text = headerKey.Length > 0 && Game.Localizer != null && Game.Localizer.Has(headerKey)
                ? L(headerKey)
                : L("ui.vendor.subtitle");

            long day = Game.MarketDay;
            _shownInReach = inReach;
            _shownDay = day;
            _discount.text = inReach ? DiscountBadge() : string.Empty;

            int row = 0;
            float rowsH = 0f; // #4076: rows differ in height now (one line per ingredient)
            if (!inReach)
            {
                // #2629: the chosen vendor walked off — say so instead of silently shrinking the list to the common deals.
                string who = _vendorName.Length > 0 ? _vendorName : L("ui.vendor.title");
                UiKit.AddText(_rows, 20, 10, PanelW - 40, 30, L("ui.vendor.step_closer").Replace("{0}", who), 18, UiKit.CyanDim, TextAnchor.MiddleLeft);
            }
            else
            {
                // The vendor's own goods first, then the themeless deals every vendor has (the ship's console: only those).
                // MarketStock is the server's own stock rule — a rotating offer shows on its days, the travelling
                // merchant's mixed stock is the same daily pick the server accepts (#2630).
                // #4194: a trade machine lists only its own theme (VendorTradeUI.Machine.cs).
                string theme = vendor != null ? vendor.Theme : string.Empty;
                var stock = _machine
                    ? MachineRows(day)
                    : BlocksBeyondTheStars.Shared.Definitions.MarketStock.ListFor(Game.MarketRecipes(), theme, day);
                foreach (var r in stock)
                {
                    rowsH += AddRow(rowsH, r);
                    row++;
                }

                if (row == 0)
                {
                    UiKit.AddText(_rows, 20, 10, PanelW - 40, 30, L("ui.vendor.empty"), 18, UiKit.CyanDim, TextAnchor.MiddleLeft);
                }
            }

            // Size the scroll content to the rows (floored at the viewport so short lists don't scroll) and
            // clamp the kept scroll position — an inventory-update rebuild mid-browse must not jump to the top.
            var rows = (RectTransform)_rows;
            float viewportH = ((RectTransform)rows.parent).rect.height;
            float contentH = Mathf.Max(rowsH + 8f, viewportH);
            rows.sizeDelta = new Vector2(rows.sizeDelta.x, contentH);
            rows.anchoredPosition = new Vector2(rows.anchoredPosition.x,
                Mathf.Clamp(rows.anchoredPosition.y, 0f, contentH - viewportH));
        }

        /// <summary>One trade at <paramref name="y"/>: give lines → get lines, each with its picture, and the Trade button.
        /// Returns the row's height (#4076: a side with three lines makes the row taller).</summary>
        private float AddRow(float y, BlocksBeyondTheStars.Shared.Definitions.RecipeDefinition r)
        {
            // #3292: priced with the flower discount the server pushed — the same rule (MarketPricing) its barter takes.
            var cost = BlocksBeyondTheStars.Shared.Definitions.MarketPricing.Inputs(r, Discount);
            bool afford = cost.All(inp => Pooled(inp) >= inp.Count);
            float rowH = Mathf.Max(RowH, Mathf.Max(r.Inputs.Count, r.Outputs.Count) * LineH + RowPad);
            float inner = rowH - 12f;

            UiKit.AddPanel(_rows, 20, y, PanelW - 40, inner, new Color(0.06f, 0.14f, 0.26f, 0.85f));

            // An ingredient the player is short of reads red on its own line (with what they hold, GiveText).
            for (int i = 0; i < r.Inputs.Count; i++)
            {
                var col = Pooled(cost[i]) >= cost[i].Count ? UiKit.TextCol : ShortCol;
                AddLine(y, inner, i, r.Inputs.Count, GiveX, GiveTextW, r.Inputs[i].Item, GiveText(r.Inputs[i], cost[i]), col);
            }

            UiKit.AddText(_rows, ArrowX, y, GetX - ArrowX - 8f, inner, "→", 22, UiKit.CyanDim, TextAnchor.MiddleCenter, FontStyle.Bold);
            for (int i = 0; i < r.Outputs.Count; i++)
            {
                var a = r.Outputs[i];
                AddLine(y, inner, i, r.Outputs.Count, GetX, GetTextW, a.Item, $"{a.Count}× {ItemName(a.Item)}", UiKit.Ok);
            }

            AddTradeButton(y + (inner - ButtonH) * 0.5f, r.Key, afford);
            return rowH;
        }

        /// <summary>#4076: one ingredient line — its picture, then "3× Iron ore" — the block of <paramref name="count"/> lines
        /// centred in the row. A group ingredient (any log) shows the item it names; no picture (the atlas not ready on a very
        /// early open) leaves the gap, so the names stay aligned.</summary>
        private void AddLine(float rowY, float inner, int index, int count, float x, float textW, string item, string text, Color col)
        {
            float top = rowY + (inner - count * LineH) * 0.5f + index * LineH;
            var icon = UiKit.AddIconSprite(_rows, x, top + (LineH - LineIcon) * 0.5f, LineIcon, IconResolver.Resolve(item, Game), IconResolver.Tint(item, Game));
            if (icon != null)
            {
                BioIcons.SyncBadge(icon, item);
            }

            var label = UiKit.AddText(_rows, x + LineIcon + 8f, top, textW, LineH, text, 18, col, TextAnchor.MiddleLeft);
            UiKit.FitLabelSingleLine(label, textW, 13, 18); // a long name shrinks instead of running into the next column
        }

        private void AddTradeButton(float y, string key, bool afford)
        {
            var btn = UiKit.AddButton(_rows, ButtonX, y, ButtonW, ButtonH,
                afford ? L("ui.vendor.trade") : L("ui.vendor.cant_afford"),
                afford ? () => Game.Network?.SendCraft(key, 1) : null);
            if (!afford)
            {
                btn.interactable = false;
                var img = btn.GetComponent<Image>();
                if (img != null)
                {
                    img.color = new Color(0.18f, 0.20f, 0.24f, 0.9f);
                }
            }
        }

        /// <summary>One ingredient of a row: "3× Iron Ore", with the flower discount "4→3× Iron Ore" (#3292), and what the
        /// player holds when it is not enough.</summary>
        private string GiveText(BlocksBeyondTheStars.Shared.Definitions.ItemAmount full, BlocksBeyondTheStars.Shared.Definitions.ItemAmount paid)
        {
            string count = paid.Count != full.Count ? $"{full.Count}→{paid.Count}×" : $"{paid.Count}×";
            int held = Pooled(paid);
            return $"{count} {IngredientName(full)}" + (held < paid.Count ? $"  ({held})" : string.Empty);
        }

        /// <summary>#2958: an ingredient in the backpack and hold — a group ingredient (any log) counts every member.</summary>
        private int Pooled(BlocksBeyondTheStars.Shared.Definitions.ItemAmount need)
        {
            int n = Pooled(need.Item);
            foreach (var member in Game.Content.GroupMembersOf(need))
            {
                n += member == need.Item ? 0 : Pooled(member);
            }

            return n;
        }

        private string IngredientName(BlocksBeyondTheStars.Shared.Definitions.ItemAmount need)
            => string.IsNullOrEmpty(need.Group) ? ItemName(need.Item) : L(BlocksBeyondTheStars.Shared.Content.GameContent.ItemGroupNameKey(need.Group));

        private int Pooled(string item)
        {
            int n = 0;
            if (Game.Personal != null)
            {
                foreach (var s in Game.Personal)
                {
                    if (s.Item == item) n += s.Count;
                }
            }

            if (Game.Cargo != null)
            {
                foreach (var s in Game.Cargo)
                {
                    if (s.Item == item) n += s.Count;
                }
            }

            return n;
        }

        private void OnDestroy()
        {
            if (_subscribed && Game?.Network != null)
            {
                Game.Network.InventoryUpdated -= OnInventory;
                Game.Network.WorldResetReceived -= OnWorldReset;
                Game.Network.TraderDiscountReceived -= OnDiscount;
            }

            // A scene-root canvas, kept (disabled) once built — it goes with the rig (#2936).
            if (_canvas != null)
            {
                Destroy(_canvas.gameObject);
            }
        }
    }
}
