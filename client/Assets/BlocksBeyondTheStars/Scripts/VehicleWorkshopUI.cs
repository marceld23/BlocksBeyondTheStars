// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The vehicle workshop's window (#4260), opened with E at a vehicle workshop block. Two rows — the speeder and the boat —
    /// each saying whether the player has their own design for it, with a button that builds what stands in the block's
    /// build box into that vehicle and one that gives it its standard design back. Both only send
    /// <see cref="NetworkClient.SendBuildVehicleDesign"/> for the block the window is bound to: the server reads the box,
    /// decides, and answers with a line (the reason of a refusal names the block in the way). A click closes the window, so
    /// the player sees the box and the answer. It also closes when the player walks away or the block is gone.
    /// </summary>
    public sealed class VehicleWorkshopUI : MonoBehaviour
    {
        public GameBootstrap Game;
        public GameMenu Menu;

        private const float W = 1920f, H = 1080f;
        private const float PanelW = 900f, PanelH = 560f;
        private const float RowX = 30f, RowW = PanelW - 60f, RowH = 96f, FirstRowY = 214f, RowGap = 12f;
        private const float BuildW = 250f, ResetW = 170f, ButtonH = 56f;

        /// <summary>The window closes when the player is farther than this from the block (blocks).</summary>
        private const float CloseRange = 10f;

        /// <summary>Seconds between two looks at whether the block still stands and the player is still near.</summary>
        private const float ReachCheckInterval = 0.25f;

        private static readonly Color RowCol = new Color(0.06f, 0.14f, 0.26f, 0.85f);
        private static readonly Color OffCol = new Color(0.18f, 0.20f, 0.24f, 0.9f);
        private static readonly string[] Kinds = { VehicleDesign.SpeederKind, VehicleDesign.BoatKind };

        private Canvas _canvas;
        private Text _keysHint;
        private readonly Text[] _status = new Text[2];
        private readonly Button[] _reset = new Button[2];
        private readonly Color[] _resetCol = new Color[2];
        private bool _built, _open, _subscribed, _dirty;
        private int _openedFrame;
        private int _x, _y, _z;
        private float _nextReachCheck;

        public bool IsOpen => _open;

        /// <summary>Opens the window bound to the vehicle workshop block on the scene cell (<paramref name="x"/>,
        /// <paramref name="y"/>, <paramref name="z"/>).</summary>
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
            Refresh();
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
                if (!WorkshopServes())
                {
                    Close(); // walked away, or the block is gone
                    return;
                }
            }

            if (_dirty)
            {
                Refresh();
            }
        }

        private void Subscribe()
        {
            if (_subscribed || Game?.Network == null)
            {
                return;
            }

            Game.OwnVehicleDesignsChanged += OnDesigns;
            Game.Network.WorldResetReceived += OnWorldReset;
            _subscribed = true;
        }

        private void OnDesigns() => _dirty |= _open;

        private void OnWorldReset(WorldReset m) => Close(); // travelling away closes the window

        private string L(string key) => Game?.Localizer?.Get(key) ?? key;

        /// <summary>Whether the bound block still stands on its cell and the player is still near it.</summary>
        private bool WorkshopServes()
        {
            if (Game.World == null || Game.Content == null)
            {
                return false;
            }

            var def = Game.Content.BlockById(Game.World.GetBlock(_x, _y, _z));
            if (def == null || def.Key != VehicleDesign.WorkshopBlock)
            {
                return false;
            }

            var p = Game.PlayerPosition;
            float dx = Game.SceneX(_x + 0.5) - p.x;
            float dy = _y + 0.5f - p.y;
            float dz = Game.SceneZ(_z + 0.5) - p.z;
            return dx * dx + dy * dy + dz * dz <= CloseRange * CloseRange;
        }

        private void Build()
        {
            if (_built)
            {
                return;
            }

            _canvas = UiKit.CreateCanvas("VehicleWorkshopUI");
            _canvas.sortingOrder = 60; // above the crafting menu (50), like the trade screen
            UiNav.Enable(_canvas.gameObject); // gamepad can drive the window (inert on KB/mouse)

            // The standard modal (#588): the scrim keeps the pad's focus inside; the panel is opaque. Built on its own canvas,
            // so it draws and takes clicks above everything of it.
            var (_, panel) = UiKit.AddModalOverlay(_canvas.transform, (W - PanelW) * 0.5f, (H - PanelH) * 0.5f, PanelW, PanelH, 0.72f);

            var title = UiKit.AddText(panel, 40f, 24f, PanelW - 80f, 40f, L("ui.vehicle_workshop.title"), 26, UiKit.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.AddOutline(title);
            UiKit.FitLabelSingleLine(title, PanelW - 80f, 18, 26);
            var hint = UiKit.AddText(panel, 40f, 72f, PanelW - 80f, 130f, L("ui.vehicle_workshop.hint"), 17, UiKit.TextCol, TextAnchor.UpperLeft);
            hint.horizontalOverflow = HorizontalWrapMode.Wrap;
            UiKit.FitLabel(hint, 12, 17);

            AddRow(panel, 0, "item.speeder.name");
            AddRow(panel, 1, "item.boat.name");

            _keysHint = UiKit.AddText(panel, 40f, PanelH - 56f, PanelW - 320f, 26f, L("ui.vendor.hint"), 14, UiKit.CyanDim, TextAnchor.MiddleLeft);
            UiKit.AddTierButton(panel, PanelW - 240f, PanelH - 66f, 200f, 46f, L("ui.action.close"), Close, ButtonTier.Quiet, "btn_close");
            _canvas.enabled = false;
            _built = true;
        }

        /// <summary>One vehicle kind's row: its name and whether the player has their own design, the build button and the
        /// reset button.</summary>
        private void AddRow(Transform panel, int index, string nameKey)
        {
            float y = FirstRowY + index * (RowH + RowGap);
            UiKit.AddPanel(panel, RowX, y, RowW, RowH, RowCol);
            float resetX = RowX + RowW - 16f - ResetW;
            float buildX = resetX - 12f - BuildW;
            float textW = buildX - RowX - 36f;

            var name = UiKit.AddText(panel, RowX + 20f, y + 14f, textW, 32f, L(nameKey), 22, UiKit.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.FitLabelSingleLine(name, textW, 14, 22);
            _status[index] = UiKit.AddText(panel, RowX + 20f, y + 50f, textW, 28f, string.Empty, 16, UiKit.TextCol, TextAnchor.MiddleLeft);

            float buttonY = y + (RowH - ButtonH) * 0.5f;
            string kind = Kinds[index];
            UiKit.AddButton(panel, buildX, buttonY, BuildW, ButtonH, L("ui.vehicle_workshop.build"), () => Ask(kind, false));
            _reset[index] = UiKit.AddButton(panel, resetX, buttonY, ResetW, ButtonH, L("ui.vehicle_workshop.reset"), () => Ask(kind, true));
            var img = _reset[index].GetComponent<Image>();
            _resetCol[index] = img != null ? img.color : Color.white;
        }

        /// <summary>Sends the build (or the reset) for the bound block and closes the window: the server answers with a
        /// line, and the box is in view again.</summary>
        private void Ask(string kind, bool reset)
        {
            Game?.Network?.SendBuildVehicleDesign(_x, _y, _z, kind, reset);
            Close();
        }

        /// <summary>Fills each row's status line and turns its reset button on only while there is a design to reset.</summary>
        private void Refresh()
        {
            _dirty = false;
            if (!_built || Game == null)
            {
                return;
            }

            for (int i = 0; i < Kinds.Length; i++)
            {
                bool own = Game.OwnVehicleDesigns.TryGetValue(Kinds[i], out var code) && !string.IsNullOrEmpty(code);
                _status[i].text = L(own ? "ui.vehicle_workshop.status_own" : "ui.vehicle_workshop.status_standard");
                _status[i].color = own ? UiKit.Ok : UiKit.TextCol;
                _reset[i].interactable = own;
                var img = _reset[i].GetComponent<Image>();
                if (img != null)
                {
                    img.color = own ? _resetCol[i] : OffCol;
                }
            }
        }

        private void OnDestroy()
        {
            if (_subscribed && Game != null)
            {
                Game.OwnVehicleDesignsChanged -= OnDesigns;
                if (Game.Network != null)
                {
                    Game.Network.WorldResetReceived -= OnWorldReset;
                }
            }

            // A scene-root canvas, kept (disabled) once built — it goes with the rig (#2936).
            if (_canvas != null)
            {
                Destroy(_canvas.gameObject);
            }
        }
    }
}
