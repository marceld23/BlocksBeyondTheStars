// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The tuning garage's screen (#4215), opened with E at a city garage's tuning console. It lists the console's four offers
    /// (<see cref="TuningGarageScreen.Offers"/> — the server's own pick and price): each with its picture, name, what it does,
    /// one line per price item with what the player holds against what it costs, and a Fit button that sends the existing
    /// <see cref="NetworkClient.SendBuildModule"/> intent. The server decides every fit (the console in reach, the parked ship in
    /// range, the price from the backpack and the ship's hold); the screen only shows what it will accept: a module the ship
    /// carries (or a higher tier of it) reads "Fitted", and a ship that is not parked near the console turns the buttons off
    /// with a line that says why. On foot the client does not see the ship's hold, so a short count is a hint, not a block.
    /// Opens and closes like the trade machine's screen; it closes when the player walks out of the console's reach or the
    /// console is gone.
    /// </summary>
    public sealed class TuningGarageUI : MonoBehaviour
    {
        public GameBootstrap Game;
        public GameMenu Menu;

        private const float W = 1920f, H = 1080f;
        private const float PanelW = 1040f, PanelH = 720f;
        private const float RowsTop = 168f, RowsBottom = 84f;
        private const float RowPad = 16f, IconSize = 72f, LineH = 24f, LineIcon = 20f;
        private const float TextX = 120f, PriceX = 520f, ButtonW = 170f, ButtonH = 56f;
        private const float ButtonX = PanelW - 40f - ButtonW;
        private const float NameW = PriceX - TextX - 16f, PriceW = ButtonX - 16f - PriceX;

        /// <summary>Seconds between two looks at whether the console still serves the player and where the ship stands.</summary>
        private const float ReachCheckInterval = 0.25f;

        private static readonly Color ShortCol = new Color(1f, 0.78f, 0.45f);
        private static readonly Color RowCol = new Color(0.06f, 0.14f, 0.26f, 0.85f);
        private static readonly Color OffCol = new Color(0.18f, 0.20f, 0.24f, 0.9f);

        private Canvas _canvas;
        private Transform _rows;
        private Text _shipLine;
        private Text _keysHint;
        private bool _built, _open, _subscribed, _dirty;
        private int _openedFrame;
        private int _x, _y, _z;
        private GarageShip _shownShip;
        private float _nextReachCheck;

        public bool IsOpen => _open;

        /// <summary>Opens the screen bound to the tuning console on the scene cell (<paramref name="x"/>, <paramref name="y"/>,
        /// <paramref name="z"/>).</summary>
        public void Open(int x, int y, int z)
        {
            Build();
            Menu?.CloseFromUi(); // mutually exclusive with the crafting/Tab menu
            _x = x;
            _y = y;
            _z = z;
            _open = true;
            _openedFrame = Time.frameCount; // so the same E press that opened it doesn't close it this frame
            _canvas.enabled = true;
            _keysHint.gameObject.SetActive(InputMap.ActiveDevice == InputDeviceKind.KeyboardMouse); // "Esc — close": keys only
            Game?.SetMenuOwner(this, true); // the cursor arbiter frees/locks from the owner set (#413)
            _nextReachCheck = Time.unscaledTime + ReachCheckInterval;
            Rebuild();
        }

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
            Subscribe();
            if (!_open)
            {
                return;
            }

            // Esc/Tab/pad B close (not E — the same E press that opened it could toggle it shut).
            if (Time.frameCount > _openedFrame && (InputMap.Down(InputAction.UiCancel) || Input.GetKeyDown(KeyCode.Tab)))
            {
                Game?.MarkMenuInputHandled(); // this Esc/Tab is consumed — no quit prompt / menu toggle on top (#413 N1)
                Close();
                return;
            }

            if (Game != null && Time.unscaledTime >= _nextReachCheck)
            {
                _nextReachCheck = Time.unscaledTime + ReachCheckInterval;
                if (!ConsoleServes())
                {
                    Close(); // walked out of the console's reach, or the console is gone
                    return;
                }

                _dirty |= CurrentShip() != _shownShip;
            }

            if (_dirty)
            {
                Rebuild();
            }
        }

        private void Subscribe()
        {
            if (_subscribed || Game?.Network == null)
            {
                return;
            }

            Game.Network.InventoryUpdated += OnInventory;
            Game.Network.ShipCombatStatusChanged += OnShipStatus;
            Game.Network.WorldResetReceived += OnWorldReset;
            Game.LandedShipsChanged += OnLandedShips;
            _subscribed = true;
        }

        private void OnInventory(InventoryUpdate m) => _dirty |= _open;

        private void OnShipStatus(ShipCombatStatus m) => _dirty |= _open;

        private void OnLandedShips() => _dirty |= _open;

        private void OnWorldReset(WorldReset m) => Close(); // travelling away from the garage closes the screen

        private string L(string key) => Game?.Localizer?.Get(key) ?? key;

        /// <summary>Whether the bound console still serves the player: it still stands on its cell, and the player is within
        /// the server's reach of it (<see cref="TuningConsoleAim.Works"/>).</summary>
        private bool ConsoleServes()
        {
            if (Game.World == null || Game.Content == null)
            {
                return false;
            }

            var def = Game.Content.BlockById(Game.World.GetBlock(_x, _y, _z));
            var p = Game.PlayerPosition;
            return def != null && TuningConsoleAim.Works(def.Key, p.x, p.y, p.z, _x, _y, _z, Game.Circumference);
        }

        /// <summary>Where the player's parked ship stands for this console: in range when any ship of the player's parked on
        /// this world stands within the garage's range (<see cref="TuningGarageScreen.ShipState"/>).</summary>
        private GarageShip CurrentShip()
        {
            string pid = Game.LocalPlayerId;
            bool known = !string.IsNullOrEmpty(pid);
            var state = TuningGarageScreen.ShipState(known, false, 0d, 0d, _x, _z, Game.Circumference);
            if (!known)
            {
                return state;
            }

            foreach (var ship in Game.LandedShips.Values)
            {
                if (ship == null || ship.OwnerId != pid)
                {
                    continue; // another player's ship, or a construction site ("build:<pid>")
                }

                var c = TuningGarageScreen.ShipCentre(ship.Origin.X, ship.Origin.Z, ship.Width, ship.Length);
                if (TuningGarageScreen.ShipState(true, true, c.X, c.Z, _x, _z, Game.Circumference) == GarageShip.InRange)
                {
                    return GarageShip.InRange;
                }
            }

            return state;
        }

        private void Build()
        {
            if (_built)
            {
                return;
            }

            _canvas = UiKit.CreateCanvas("TuningGarageUI");
            _canvas.sortingOrder = 60; // above the crafting menu (50), like the trade screen
            UiNav.Enable(_canvas.gameObject); // gamepad can drive the screen (inert on KB/mouse)

            // The standard modal (#588): the scrim keeps the pad's focus inside; the panel is opaque. Built last on its own
            // canvas, so it draws and takes clicks above everything of it.
            var (_, panel) = UiKit.AddModalOverlay(_canvas.transform, (W - PanelW) * 0.5f, (H - PanelH) * 0.5f, PanelW, PanelH, 0.72f);

            var title = UiKit.AddText(panel, 40f, 24f, PanelW - 80f, 40f, L("ui.garage.title"), 26, UiKit.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.AddOutline(title);
            UiKit.FitLabelSingleLine(title, PanelW - 80f, 18, 26);
            var hint = UiKit.AddText(panel, 40f, 70f, PanelW - 80f, 48f, L("ui.garage.hint"), 17, UiKit.TextCol, TextAnchor.UpperLeft);
            hint.horizontalOverflow = HorizontalWrapMode.Wrap;
            UiKit.FitLabel(hint, 13, 17);
            var materials = UiKit.AddText(panel, 40f, 120f, PanelW - 80f, 22f, L("ui.garage.materials"), 15, UiKit.CyanDim, TextAnchor.MiddleLeft);
            UiKit.FitLabelSingleLine(materials, PanelW - 80f, 12, 15);
            _shipLine = UiKit.AddText(panel, 40f, 142f, PanelW - 80f, 24f, string.Empty, 16, UiKit.Warn, TextAnchor.MiddleLeft, FontStyle.Bold);

            // The offers live in a masked scroll viewport (a long description or a price of three items can outgrow the panel).
            var content = UiKit.AddScrollViewport(panel, "Offers", 0f, RowsTop, PanelW, PanelH - RowsTop - RowsBottom, out var scroll);
            UiKit.AddInlineScrollbar(scroll);
            _rows = content;

            _keysHint = UiKit.AddText(panel, 40f, PanelH - 56f, PanelW - 320f, 26f, L("ui.vendor.hint"), 14, UiKit.CyanDim, TextAnchor.MiddleLeft);
            UiKit.AddTierButton(panel, PanelW - 240f, PanelH - 66f, 200f, 46f, L("ui.action.close"), Close, ButtonTier.Quiet, "btn_close");
            _canvas.enabled = false;
            _built = true;
        }

        private void Rebuild()
        {
            _dirty = false;
            if (!_built || Game == null || Game.Content == null)
            {
                return;
            }

            for (int i = _rows.childCount - 1; i >= 0; i--)
            {
                Destroy(_rows.GetChild(i).gameObject);
            }

            _shownShip = CurrentShip();
            _shipLine.text = _shownShip == GarageShip.Away ? L("ui.garage.ship_away") : string.Empty;
            UiKit.FitLabelSingleLine(_shipLine, PanelW - 80f, 12, 16);

            List<GarageOffer> offers = TuningGarageScreen.Offers(Game.Content, _x, _y, _z, Game.Circumference, Game.ShipCombat?.Modules);
            float y = 6f;
            foreach (var offer in offers)
            {
                y += AddOffer(y, offer);
            }

            // Size the scroll content to the rows (floored at the viewport so a short list doesn't scroll) and clamp the kept
            // scroll position — an inventory-update rebuild mid-browse must not jump to the top.
            var rows = (RectTransform)_rows;
            float viewportH = ((RectTransform)rows.parent).rect.height;
            float contentH = Mathf.Max(y + 8f, viewportH);
            rows.sizeDelta = new Vector2(rows.sizeDelta.x, contentH);
            rows.anchoredPosition = new Vector2(rows.anchoredPosition.x, Mathf.Clamp(rows.anchoredPosition.y, 0f, contentH - viewportH));
        }

        /// <summary>One offer at <paramref name="y"/>: picture, name and what it does on the left, one line per price item in
        /// the middle, the Fit button (or "Fitted") on the right. Returns the row's height.</summary>
        private float AddOffer(float y, GarageOffer offer)
        {
            float rowH = Mathf.Max(120f, Mathf.Max(IconSize, offer.Price.Count * LineH) + 2f * RowPad);
            float inner = rowH - 10f;
            UiKit.AddPanel(_rows, 20f, y, PanelW - 60f, inner, RowCol);

            var sprite = IconResolver.Resolve(offer.Key, Game);
            float iconY = y + (inner - IconSize) * 0.5f;
            if (sprite != null)
            {
                UiKit.AddIconSprite(_rows, 36f, iconY, IconSize, sprite, IconResolver.Tint(offer.Key, Game));
            }
            else
            {
                UiKit.AddIcon(_rows, 36f, iconY, IconSize, "cat_modules");
            }

            var name = UiKit.AddText(_rows, TextX, y + 10f, NameW, 28f, L($"module.{offer.Key}.name"), 20, UiKit.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.FitLabelSingleLine(name, NameW, 14, 20);
            var desc = UiKit.AddText(_rows, TextX, y + 40f, NameW, inner - 48f, L($"module.{offer.Key}.desc"), 15, UiKit.TextCol, TextAnchor.UpperLeft);
            desc.horizontalOverflow = HorizontalWrapMode.Wrap;
            UiKit.FitLabel(desc, 11, 15);

            float top = y + (inner - offer.Price.Count * LineH) * 0.5f;
            for (int i = 0; i < offer.Price.Count; i++)
            {
                AddPriceLine(top + i * LineH, offer.Price[i]);
            }

            AddFitButton(y + (inner - ButtonH) * 0.5f, offer);
            return rowH;
        }

        /// <summary>One price item: its picture, then "2/5× Titanium ingot" — held against needed. A short count reads amber, not
        /// red: on foot the ship's hold is unseen, and it pays too.</summary>
        private void AddPriceLine(float top, ItemAmount need)
        {
            string item = need.Item;
            UiKit.AddIconSprite(_rows, PriceX, top + (LineH - LineIcon) * 0.5f, LineIcon, IconResolver.Resolve(item, Game), IconResolver.Tint(item, Game));
            int have = TuningGarageScreen.Have(Game.Content, need, Game.Personal, Game.Cargo);
            string itemName = string.IsNullOrEmpty(need.Group)
                ? ItemNames.Display(Game.Localizer, item)
                : L(BlocksBeyondTheStars.Shared.Content.GameContent.ItemGroupNameKey(need.Group));
            var label = UiKit.AddText(_rows, PriceX + LineIcon + 8f, top, PriceW - LineIcon - 8f, LineH,
                $"{have}/{need.Count}× {itemName}", 16, have >= need.Count ? UiKit.TextCol : ShortCol, TextAnchor.MiddleLeft);
            UiKit.FitLabelSingleLine(label, PriceW - LineIcon - 8f, 12, 16);
        }

        /// <summary>The row's button: Fit sends the build intent for the module; a fitted (or superseded) module reads
        /// "Fitted", and a ship that is away turns the button off.</summary>
        private void AddFitButton(float y, GarageOffer offer)
        {
            if (offer.Fitted)
            {
                UiKit.AddText(_rows, ButtonX, y, ButtonW, ButtonH, L("ui.garage.fitted"), 18, UiKit.Ok, TextAnchor.MiddleCenter, FontStyle.Bold);
                return;
            }

            bool can = TuningGarageScreen.CanFit(offer, _shownShip);
            string key = offer.Key;
            var btn = UiKit.AddButton(_rows, ButtonX, y, ButtonW, ButtonH, L("ui.garage.fit"),
                can ? () => Game.Network?.SendBuildModule(key) : (System.Action)null);
            if (!can)
            {
                btn.interactable = false;
                var img = btn.GetComponent<Image>();
                if (img != null)
                {
                    img.color = OffCol;
                }
            }
        }

        private void OnDestroy()
        {
            if (_subscribed && Game != null)
            {
                if (Game.Network != null)
                {
                    Game.Network.InventoryUpdated -= OnInventory;
                    Game.Network.ShipCombatStatusChanged -= OnShipStatus;
                    Game.Network.WorldResetReceived -= OnWorldReset;
                }

                Game.LandedShipsChanged -= OnLandedShips;
            }

            // A scene-root canvas, kept (disabled) once built — it goes with the rig (#2936).
            if (_canvas != null)
            {
                Destroy(_canvas.gameObject);
            }
        }
    }
}
