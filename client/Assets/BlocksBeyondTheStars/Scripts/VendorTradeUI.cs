// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Localization;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The trade screen of the credit market (#4235, docs/developer/ECONOMY.md), opened with E at a settlement/station vendor,
    /// at a trade machine (<c>VendorTradeUI.Machine.cs</c>) or at the ship's own trade console (vendor 0). It is a shop: the
    /// <b>Buy</b> side lists the counter's lots for today, the <b>Sell</b> side the player's goods the counter buys, with the
    /// wallet and the vendor's purse in the header. Everything it shows comes from the server's quote
    /// (<see cref="MarketQuote"/>, asked for on open, after every trade, on a new market day and every few seconds while
    /// open — other players move the same stock and purse); a larger quantity is previewed with the shared price rules
    /// (<see cref="MarketScreen"/>) exactly as the server will settle it. Buying and selling send intents
    /// (<see cref="NetworkClient.SendMarketBuy"/>, <see cref="NetworkClient.SendMarketSell"/>,
    /// <see cref="NetworkClient.SendMarketBuyBlueprint"/>); the server decides every trade.
    /// <para>#2626 / #2629: the screen is bound to the counter the player chose — a vendor NPC (its id), a trade machine, or the
    /// console. The title names that vendor, a header line says what it deals in (<c>ui.vendor.theme.&lt;theme&gt;</c>). While the
    /// vendor stands within the server's vendor reach (<see cref="VendorReach.StillServes"/>) the lists stay, however it steps
    /// about; beyond it they give way to "Step closer to … to trade" and come back when it returns.</para>
    /// <para>Partials: <c>.Layout.cs</c> (the panel and the header), <c>.Quotes.cs</c> (asking, quotes, trade results),
    /// <c>.Buy.cs</c> / <c>.Sell.cs</c> (the two lists), <c>.Machine.cs</c> (bound to a trade machine).</para>
    /// </summary>
    public sealed partial class VendorTradeUI : MonoBehaviour
    {
        public GameBootstrap Game;
        public GameMenu Menu;

        /// <summary>Seconds between two looks at whether the bound counter still serves the player and whether to ask again.</summary>
        private const float ReachCheckInterval = 0.25f;

        private bool _built, _open, _subscribed;
        private int _openedFrame;

        private int _vendorId;                      // #2626: the vendor NPC this screen trades with (0 = the console or a machine)
        private string _vendorTitle = string.Empty; // "Name · Role" as last seen (kept while the vendor is out of sight)
        private string _vendorName = string.Empty;  // the name the "step closer" line uses
        private bool _shownInReach;                 // the reach state the screen was last built for
        private long _shownDay;                     // the market day the screen last asked for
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

        /// <summary>Shows the screen for the binding just set (a vendor, the console or a trade machine) and asks for its quote.</summary>
        private void ShowScreen()
        {
            _vendorTitle = string.Empty;
            _vendorName = string.Empty;
            ForgetQuote();
            _open = true;
            _openedFrame = Time.frameCount; // so the same E press that opened it doesn't close it this frame
            _canvas.enabled = true;
            _keysHint.gameObject.SetActive(InputMap.ActiveDevice == InputDeviceKind.KeyboardMouse); // "Esc — close": keys only
            Game?.SetMenuOwner(this, true); // the cursor arbiter frees/locks from the owner set (#413)
            _nextReachCheck = Time.unscaledTime + ReachCheckInterval;
            Rebuild();
            if (_shownInReach)
            {
                AskQuote();
            }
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

            if (_open && Game != null && Time.unscaledTime >= _nextReachCheck)
            {
                _nextReachCheck = Time.unscaledTime + ReachCheckInterval;
                LookAtCounter();
            }
        }

        /// <summary>A few times a second: #2626 — the bound counter stepped out of (or back into) the server's reach: redo the
        /// screen (and ask again on the way back); a new market day: ask at once; otherwise ask every few seconds
        /// (<see cref="MarketScreen.ShouldAsk"/>).</summary>
        private void LookAtCounter()
        {
            bool inReach = BoundVendorServes(out _);
            long day = Game.MarketDay;
            if (inReach != _shownInReach)
            {
                Rebuild();
                if (inReach)
                {
                    AskQuote();
                }
            }
            else if (inReach && day != _shownDay)
            {
                _shownDay = day;
                AskQuote();
            }
            else if (inReach && MarketScreen.ShouldAsk(_quote, day, _quoteAt, _lastAsk, Time.unscaledTime))
            {
                AskQuote();
            }
        }

        private void Subscribe()
        {
            if (_subscribed || Game?.Network == null)
            {
                return;
            }

            Game.Network.InventoryUpdated += OnInventory;
            Game.Network.WorldResetReceived += OnWorldReset;
            Game.Network.TraderDiscountReceived += OnDiscount;
            Game.Network.MarketQuoteReceived += OnQuote;
            Game.Network.MarketTradeResultReceived += OnTradeResult;
            _subscribed = true;
        }

        private void OnInventory(InventoryUpdate m)
        {
            if (_open)
            {
                Rebuild(); // a trade changed the wallet and the goods held → refresh the header, the counts and the states
            }
        }

        private void OnWorldReset(WorldReset m) => Close(); // travelling away from the vendor closes the screen

        /// <summary>#3292: the flower discount changed (gear put on or off, an ally walked up or away) — the server prices the
        /// lots with it, so ask for a fresh quote (and show the new badge).</summary>
        private void OnDiscount(TraderDiscountInfo m)
        {
            if (_open)
            {
                RefreshHeader();
                if (_shownInReach)
                {
                    AskQuote();
                }
            }
        }

        /// <summary>#3292: the trader discount the server last pushed, as the fraction the price rules take (0..0.25).</summary>
        private double Discount => Game?.Network != null ? MarketScreen.Discount(Game.Network.TraderDiscountPercent) : 0.0;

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

        /// <summary>An amount of credits with its unit ("35 Cr") — <see cref="CreditsText"/>, the one way every screen writes it.</summary>
        private string Cr(int credits) => CreditsText.Amount(credits, L(CreditsText.UnitKey));

        /// <summary>A whole number for a line of text, culture-free.</summary>
        private static string Num(int n) => n.ToString(System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>The vendor this screen is bound to, if it is still around (null at the ship's console or once it left).</summary>
        private NetNpc BoundVendor() => _vendorId != 0 ? VendorReach.ById(Game.Npcs, _vendorId) : null;

        /// <summary>The machine theme the intents name: the bound machine's, or empty (a vendor or the console).</summary>
        private string CounterTheme => _machine ? _machineTheme : string.Empty;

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
        /// dyed/glowing and shape suffixes — so a good over a modified item never renders a bracketed key like
        /// <c>[item.stone#t3f6fb0.name]</c>. The form is named through <see cref="ItemNames.ShapeLabel"/>: a built-in form
        /// by its <c>ui.shape.*</c> key, a player form by its own name (or "own form") — never a key built from a number
        /// that is no <see cref="BlockShape"/> member.</summary>
        private string ItemName(string item)
        {
            if (DoorKeys.LockOf(item) is var lockId and not 0u)
            {
                return ItemNames.DoorKeyName(Game.Localizer, Game.Network?.DoorLocks.NameOf(lockId)); // #4620
            }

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
            string form = shape != 0 && Game?.Localizer != null
                ? ItemNames.ShapeLabel(Game.Localizer, shape, idx => Game.CustomShapes?.NameOf(idx))
                : string.Empty;
            if (form.Length != 0)
            {
                name += " · " + form;
            }

            return name;
        }

        /// <summary>The plain <paramref name="item"/> in the backpack and (aboard) the ship's hold.</summary>
        private int Held(string item) => MarketScreen.Held(Game.Personal, Game.Cargo, item);

        /// <summary>Turns a row's button off, greyed like the old screen's "Not enough".</summary>
        private static void Disable(Button btn)
        {
            btn.interactable = false;
            var img = btn.GetComponent<Image>();
            if (img != null)
            {
                img.color = OffCol;
            }
        }

        private void OnDestroy()
        {
            if (_subscribed && Game?.Network != null)
            {
                Game.Network.InventoryUpdated -= OnInventory;
                Game.Network.WorldResetReceived -= OnWorldReset;
                Game.Network.TraderDiscountReceived -= OnDiscount;
                Game.Network.MarketQuoteReceived -= OnQuote;
                Game.Network.MarketTradeResultReceived -= OnTradeResult;
            }

            // A scene-root canvas, kept (disabled) once built — it goes with the rig (#2936).
            if (_canvas != null)
            {
                Destroy(_canvas.gameObject);
            }
        }
    }
}
