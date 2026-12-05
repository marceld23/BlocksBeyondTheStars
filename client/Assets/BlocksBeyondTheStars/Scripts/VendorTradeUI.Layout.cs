// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The trade screen's panel (#4235): the header (the vendor's name and trade on the left, "Your credits" and "Vendor's
    /// purse" and the flower badge on the right), the two scrolling lists side by side — Buy on the left, Sell on the right —
    /// a notice line that takes their place while the counter does not serve the player, and the footer (the last trade's
    /// line, the keys hint, Close). One modal on its own canvas, built in one go, so it draws and takes clicks above
    /// everything of it.
    /// </summary>
    public sealed partial class VendorTradeUI
    {
        private const float W = 1920f, H = 1080f;
        private const float PanelW = 1600f, PanelH = 880f;
        private const float HeaderRightW = 560f;
        private const float ListTop = 156f, ListBottom = 100f;
        private const float ColGap = 20f, ColW = (PanelW - 2f * 20f - ColGap) * 0.5f;

        private static readonly Color RowCol = new Color(0.06f, 0.14f, 0.26f, 0.85f);
        private static readonly Color OffCol = new Color(0.18f, 0.20f, 0.24f, 0.9f);
        private static readonly Color ShortCol = new Color(1f, 0.55f, 0.55f);
        private static readonly Color StruckCol = new Color(0.62f, 0.68f, 0.76f);

        private Canvas _canvas;
        private Text _title;
        private Text _subtitle;    // #2629: what the bound counter deals in (the generic line before the first quote)
        private Text _discount;    // #3292: the flower discount badge ("Flower discount: 25 % off"), empty without one
        private Text _wallet;      // "Your credits: 120 Cr"
        private Text _purse;       // "Vendor's purse: 400 Cr" — hidden for a counter that only sells
        private Text _notice;      // "Step closer …", a refusal, "Looking at the prices …" — in place of the lists
        private Text _status;      // how the last trade went
        private Text _keysHint;    // "Esc — close": keys only
        private GameObject _buyColumn, _sellColumn;
        private Transform _buyRows, _sellRows;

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
            // the world shone through the trade rows. The only thing on this canvas, so it draws and takes clicks on top.
            var (_, panel) = UiKit.AddModalOverlay(_canvas.transform, (W - PanelW) * 0.5f, (H - PanelH) * 0.5f, PanelW, PanelH, 0.72f);
            BuildHeader(panel);

            _buyColumn = BuildColumn(panel, "Buy", 20f, L("ui.market.buy_heading"), out _buyRows);
            _sellColumn = BuildColumn(panel, "Sell", 20f + ColW + ColGap, L("ui.market.sell_heading"), out _sellRows);
            _notice = UiKit.AddText(panel, 40f, ListTop + 8f, PanelW - 80f, 80f, string.Empty, 18, UiKit.CyanDim, TextAnchor.UpperLeft);
            _notice.horizontalOverflow = HorizontalWrapMode.Wrap;

            _status = UiKit.AddText(panel, 40f, PanelH - 88f, PanelW - 320f, 28f, string.Empty, 17, UiKit.TextCol, TextAnchor.MiddleLeft);
            _keysHint = UiKit.AddText(panel, 40f, PanelH - 52f, PanelW - 320f, 26f, L("ui.vendor.hint"), 14, UiKit.CyanDim, TextAnchor.MiddleLeft);
            UiKit.AddTierButton(panel, PanelW - 240f, PanelH - 66f, 200f, 46f, L("ui.action.close"), Close, ButtonTier.Quiet, "btn_close");
            _built = true;
        }

        /// <summary>The header: title and trade line on the left; wallet, purse and the flower badge on the right.</summary>
        private void BuildHeader(Transform panel)
        {
            float leftW = PanelW - 80f - HeaderRightW - 20f;
            float rightX = PanelW - 40f - HeaderRightW;
            _title = UiKit.AddText(panel, 40f, 22f, leftW, 40f, string.Empty, 26, UiKit.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.AddOutline(_title);
            _subtitle = UiKit.AddText(panel, 40f, 70f, leftW, 26f, L("ui.vendor.subtitle"), 18, UiKit.CyanDim, TextAnchor.MiddleLeft);
            _wallet = UiKit.AddText(panel, rightX, 20f, HeaderRightW, 32f, string.Empty, 22, UiKit.Cyan, TextAnchor.MiddleRight, FontStyle.Bold);
            _purse = UiKit.AddText(panel, rightX, 56f, HeaderRightW, 26f, string.Empty, 17, UiKit.CyanDim, TextAnchor.MiddleRight);
            _discount = UiKit.AddText(panel, rightX, 86f, HeaderRightW, 24f, string.Empty, 15, UiKit.Ok, TextAnchor.MiddleRight, FontStyle.Bold);
        }

        /// <summary>One list: its heading over a masked scroll viewport (long lists scroll like the old list did). Returns the
        /// column's root (hidden with its list while the notice shows) and hands out the rows' content.</summary>
        private static GameObject BuildColumn(Transform panel, string name, float x, string heading, out Transform rows)
        {
            var column = new GameObject(name + "Column", typeof(RectTransform));
            column.transform.SetParent(panel, false);
            UiKit.Place(column, x, 0f, ColW, PanelH);
            var label = UiKit.AddText(column.transform, 20f, ListTop - 36f, ColW - 40f, 30f, heading, 21, UiKit.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.FitLabelSingleLine(label, ColW - 40f, 14, 21);
            var content = UiKit.AddScrollViewport(column.transform, name + "Rows", 0f, ListTop, ColW, PanelH - ListTop - ListBottom, out var scroll);
            UiKit.AddInlineScrollbar(scroll);
            rows = content;
            return column;
        }

        /// <summary>Redoes the whole screen from the bound counter and the last quote: the header, then either the notice or
        /// the two lists. Keeps each list's scroll position — a refresh mid-browse must not jump to the top.</summary>
        private void Rebuild()
        {
            if (!_built || Game == null)
            {
                return;
            }

            bool inReach = BoundVendorServes(out var vendor);
            _shownInReach = inReach;
            _shownDay = Game.MarketDay;
            _shownSignature = MarketScreen.Signature(_quote);
            NameCounter(vendor);
            RefreshHeader();
            ClearRows(_buyRows);
            ClearRows(_sellRows);

            string notice = Notice(inReach);
            _notice.text = notice;
            _notice.gameObject.SetActive(notice.Length > 0);
            _buyColumn.SetActive(notice.Length == 0);
            _sellColumn.SetActive(notice.Length == 0);
            if (notice.Length > 0)
            {
                return;
            }

            FitRows(_buyRows, BuildBuyRows());
            FitRows(_sellRows, BuildSellRows());
        }

        /// <summary>What shows instead of the lists, or empty: #2629 "step closer" while the bound vendor walked off, the
        /// counter's refusal (a server token), or "looking at the prices" until the first quote arrives.</summary>
        private string Notice(bool inReach)
        {
            if (!inReach)
            {
                string who = _vendorName.Length > 0 ? _vendorName : L("ui.vendor.title");
                return L("ui.vendor.step_closer").Replace("{0}", who);
            }

            if (_quote == null)
            {
                return L("ui.market.asking");
            }

            return !string.IsNullOrEmpty(_quote.Refusal) ? Game.ServerTokenText(_quote.Refusal) : string.Empty;
        }

        /// <summary>#2626: the title names the bound vendor ("Name · Role", kept while it is out of sight), a machine its own
        /// name (#4194), the ship's console "Trade console".</summary>
        private void NameCounter(NetNpc vendor)
        {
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
            else if (_vendorId == 0)
            {
                _vendorTitle = _vendorName = L("ui.market.console_title");
            }

            _title.text = _vendorTitle.Length > 0 ? _vendorTitle : L("ui.vendor.title");
            UiKit.FitLabelSingleLine(_title, PanelW - 80f - HeaderRightW - 20f, 18, 26); // "Name, Profession" stays on its row
            string theme = _quote != null && !string.IsNullOrEmpty(_quote.Theme) ? _quote.Theme
                : _machine ? _machineTheme
                : vendor != null ? vendor.Theme : string.Empty;
            string headerKey = VendorReach.ThemeHeaderKey(theme);
            _subtitle.text = headerKey.Length > 0 && Game.Localizer != null && Game.Localizer.Has(headerKey)
                ? L(headerKey)
                : L("ui.vendor.subtitle");
        }

        /// <summary>The right side of the header: the wallet (<see cref="GameBootstrap.Credits"/>), the vendor's purse (from the
        /// quote; hidden for a counter that only sells and has nothing to pay) and the flower badge.</summary>
        private void RefreshHeader()
        {
            if (!_built || Game == null)
            {
                return;
            }

            _wallet.text = L("ui.market.your_credits").Replace("{0}", Cr(Game.Credits));
            bool purse = _shownInReach && _quote != null && string.IsNullOrEmpty(_quote.Refusal) && MarketScreen.ShowPurse(_quote);
            _purse.text = purse ? L("ui.market.purse").Replace("{0}", Cr(_quote.Purse)) : string.Empty;
            _discount.text = _shownInReach ? DiscountBadge() : string.Empty;
            UiKit.FitLabelSingleLine(_wallet, HeaderRightW, 14, 22);
            UiKit.FitLabelSingleLine(_purse, HeaderRightW, 12, 17);
            UiKit.FitLabelSingleLine(_discount, HeaderRightW, 11, 15);
        }

        private void ClearRows(Transform rows)
        {
            for (int i = rows.childCount - 1; i >= 0; i--)
            {
                Destroy(rows.GetChild(i).gameObject);
            }
        }

        /// <summary>Sizes a list's content to its rows (floored at the viewport, so a short list does not scroll) and clamps the
        /// kept scroll position. The content stretches across its viewport, so its width stays the viewport's (an x of 0,
        /// #4247).</summary>
        private static void FitRows(Transform rowsTransform, float rowsH)
        {
            var rows = (RectTransform)rowsTransform;
            float viewportH = ((RectTransform)rows.parent).rect.height;
            float contentH = Mathf.Max(rowsH + 8f, viewportH);
            rows.sizeDelta = new Vector2(0f, contentH);
            rows.anchoredPosition = new Vector2(rows.anchoredPosition.x, Mathf.Clamp(rows.anchoredPosition.y, 0f, contentH - viewportH));
        }

        /// <summary>A quiet line in a list ("Nothing for sale today", "Looking for …").</summary>
        private void AddListLine(Transform rows, float y, string text)
        {
            var line = UiKit.AddText(rows, 20f, y + 8f, ColW - 50f, 30f, text, 17, UiKit.CyanDim, TextAnchor.MiddleLeft);
            line.horizontalOverflow = HorizontalWrapMode.Wrap;
        }
    }
}
