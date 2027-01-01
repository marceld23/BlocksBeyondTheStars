// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Modal text-entry overlay for radio beacons (item 37): pops up when the player places a beacon ("name it")
    /// or presses E on one they own ("rename it"). Type a label, Enter confirms, Esc cancels. Like the other modal
    /// panels (trade/dock), it frees the cursor and pauses on-foot control via <c>GameBootstrap.MenuOpen</c>, so
    /// typing never leaks into movement/placement. The label is free-form; the server trims + clamps it.
    /// <para>#2717: at your own base core (<see cref="OpenBase"/>) a panel under the card lists who lives at the base —
    /// asked from the server when the screen opens and filled in when the answer arrives (<see cref="BaseResidentText"/>).</para>
    /// <para>#2996: a player may have several bases on one body — the screen names its base by the core cell. #2999: at a base
    /// core and at the own station's core a strip above the card shows the yield ready to collect (<c>BeaconLabelUi.Yield.cs</c>).</para>
    /// </summary>
    public sealed partial class BeaconLabelUi : UiPanel
    {
        private Text _title;
        private Text _keysHint; // "Confirm — Enter · Cancel — Esc": shown only with a keyboard in hand
        private InputField _input;
        private System.Action<string> _onConfirm;

        // #2717: the resident list under the card (base core only). #2775: it scrolls — a base holds up to 32 people.
        private const float InfoTextW = 708f; // the scroll list's row width (736 viewport − 16 padding) minus the text's margins
        private GameObject _infoPanel;
        private ScrollRect _infoScroll;
        private LayoutElement _infoRow;
        private Text _info;
        private Button _residentsSwitch; // #4901: switches the base's residents off and on again
        private bool _residentsOff;
        private NetworkClient _residentsSource; // the client whose BaseResidentsReceived this listens to
        private string _residentsBody = string.Empty;
        private Vector3Int _residentsCell;

        protected override string CanvasName => "BeaconLabelUI";

        // pad: reach OK / Cancel; the name field needs #1211 to type
        protected override int CanvasSortingOrder => 58; // above the HUD/chat, below the world map (60)

        protected override void OnDestroy()
        {
            if (_residentsSource != null)
            {
                _residentsSource.BaseResidentsReceived -= OnBaseResidents;
                _residentsSource.YieldStatusReceived -= OnYieldStatus;
                _residentsSource = null;
            }

            base.OnDestroy();
        }

        /// <summary>Opens the overlay with a title + a starting value; <paramref name="onConfirm"/> gets the typed
        /// label when the player confirms with Enter (never called on cancel).</summary>
        public void Open(string title, string current, System.Action<string> onConfirm)
        {
            EnsureCanvas();
            _residentsBody = string.Empty; // a beacon or a station has no resident list
            SetInfo(null);
            ClearYield(); // #2999: only a base core or the own station's core shows its yield
            _onConfirm = onConfirm;
            _title.text = title;
            UiKit.FitLabelSingleLine(_title, 412f, 16, 26); // "Name this floor" / "Rename the beam pad" in every language
            _input.text = current ?? string.Empty;
            // "Confirm — Enter · Cancel — Esc" names keyboard keys: only with a keyboard in hand (a pad has its hint strip,
            // a tablet the two buttons).
            _keysHint.gameObject.SetActive(InputMap.ActiveDevice == InputDeviceKind.KeyboardMouse);
            ShowCanvas();

            SetMenuOwned(true); // freezes player control + frees the cursor via the arbiter (#413)
            if (InputMap.ActiveDevice != InputDeviceKind.Gamepad)
            {
                // A focused InputField swallows the navigation axes, so auto-activating it would strand a
                // pad player in a field they cannot type into OR leave (#1198). On a pad, UiNav focuses the
                // buttons instead and the suggested name is confirmed with A. Typing arrives with #1211.
                _input.ActivateInputField();
                _input.Select();
            }
        }

        /// <summary>#2717: the base core screen — the rename field, and under it who lives at the base whose core stands at
        /// <paramref name="cell"/> on <paramref name="bodyId"/> (#2996). The list is asked from the server now and shows when
        /// the answer arrives (an older server never answers: the screen stays the rename field alone). #2999: the yield strip
        /// above the card is asked for too.</summary>
        public void OpenBase(string title, string current, string bodyId, Vector3Int cell, System.Action<string> onConfirm)
        {
            Open(title, current, onConfirm);
            var net = ListenTo();
            if (net == null)
            {
                return;
            }

            _residentsBody = bodyId ?? string.Empty;
            _residentsCell = cell;
            net.SendRequestBaseResidents(_residentsBody, cell.x, cell.y, cell.z);
            ShowBaseYield(_residentsBody, cell);
        }

        /// <summary>#2999: the own station's core screen — the rename field and the yield strip.</summary>
        public void OpenStation(string title, string current, string stationId, System.Action<string> onConfirm)
        {
            Open(title, current, onConfirm);
            if (ListenTo() != null)
            {
                ShowStationYield(stationId);
            }
        }

        /// <summary>Subscribes once to the current client's answers (resident list, yield status).</summary>
        private NetworkClient ListenTo()
        {
            var net = Game != null ? Game.Network : null;
            if (net == null || ReferenceEquals(_residentsSource, net))
            {
                return net;
            }

            if (_residentsSource != null)
            {
                _residentsSource.BaseResidentsReceived -= OnBaseResidents;
                _residentsSource.YieldStatusReceived -= OnYieldStatus;
            }

            _residentsSource = net;
            net.BaseResidentsReceived += OnBaseResidents;
            net.YieldStatusReceived += OnYieldStatus;
            return net;
        }

        private void OnBaseResidents(BaseResidentList list)
        {
            if (!Shown || list == null || _residentsBody.Length == 0 || list.BodyId != _residentsBody)
            {
                return; // closed, or the answer for another screen
            }

            bool cellKnown = list.CellX != 0 || list.CellY != 0 || list.CellZ != 0; // an older server sends no cell
            if (cellKnown && (list.CellX != _residentsCell.x || list.CellY != _residentsCell.y || list.CellZ != _residentsCell.z))
            {
                return; // the answer for another of the player's bases on this body (#2996)
            }

            ShowResidents(list);
        }

        /// <summary>The list and under it the switch. #4901: the switch names what a press does; an older server sends none, then it stays away.</summary>
        private void ShowResidents(BaseResidentList list)
        {
            SetInfo(BaseResidentText.Format(list, L));
            string key = BaseResidentText.SwitchKey(list);
            _residentsOff = list.SwitchedOff;
            _residentsSwitch.gameObject.SetActive(key.Length > 0);
            if (key.Length > 0)
            {
                var label = _residentsSwitch.GetComponentInChildren<Text>(true);
                label.text = L(key);
                UiKit.FitButtonLabel(label);
            }
        }

        /// <summary>Asks the server to switch the residents; its answer is the new list.</summary>
        private void SwitchResidents()
        {
            if (Shown && _residentsBody.Length > 0)
            {
                _residentsSource?.SendBaseResidents(_residentsBody, _residentsCell.x, _residentsCell.y, _residentsCell.z, on: _residentsOff);
            }
        }

        /// <summary>Shows <paramref name="text"/> in the panel under the card; null or empty hides the panel.</summary>
        private void SetInfo(string text)
        {
            if (!IsBuilt)
            {
                return;
            }

            bool show = !string.IsNullOrEmpty(text);
            _info.text = show ? text : string.Empty;
            _infoPanel.SetActive(show);
            if (show)
            {
                // The text's width is fixed, so its preferred height is the wrapped text; the row takes that height and
                // the scroll list grows with it (a long list scrolls, a short one fits as before).
                float textH = _info.preferredHeight;
                _info.rectTransform.sizeDelta = new Vector2(InfoTextW, textH + 4f);
                float rowH = textH + 12f;
                ((RectTransform)_infoRow.transform).sizeDelta = new Vector2(0f, rowH);
                _infoRow.minHeight = _infoRow.preferredHeight = rowH;
                _infoScroll.verticalNormalizedPosition = 1f; // the title first
            }
        }

        private void Update()
        {
            if (!Shown)
            {
                return;
            }

            if (Time.frameCount != OpenFrame &&
                (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
            {
                Confirm();
                return;
            }

            if (CancelPressed(skipOpenFrame: false))
            {
                ConsumeMenuInput(); // this Esc is consumed — don't also pop the quit prompt (#413 N1)
                Close(); // cancel — no callback, nothing placed/renamed
            }
        }

        private void Confirm()
        {
            if (!Shown)
            {
                return; // Enter + onEndEdit can both fire for the same submit — first one wins
            }

            string label = _input.text?.Trim() ?? string.Empty;
            var cb = _onConfirm;
            Close();
            cb?.Invoke(label);
        }

        private void Close()
        {
            _onConfirm = null;
            _residentsBody = string.Empty;
            ClearYield();
            HideCanvas();

            SetMenuOwned(false); // arbiter re-locks only once NO other panel is open (#413)
        }

        protected override void BuildChrome(Transform root)
        {
            // Dim the screen behind the modal so it reads as the focus (Place anchors top-left, 1920x1080 ref). #3662: a modal
            // scrim (the pad's focus stays inside the dialog) — everything hangs off it, at the canvas's own coordinates.
            root = UiKit.AddModalDim(root, 0.45f).transform;

            // Centred card — opaque, like every text-carrying panel (#3662).
            const float w = 460f, h = 236f;
            float x = (1920f - w) * 0.5f, y = (1080f - h) * 0.5f;
            UiKit.AddDialogPanel(root, x, y, w, h);

            _title = UiKit.AddText(root, x + 24, y + 22, w - 48, 30, string.Empty, 26, UiKit.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.AddOutline(_title);

            _input = UiKit.AddInput(root, x + 24, y + 72, w - 48, 44, string.Empty, null, L("ui.beacon.placeholder"));
            _input.characterLimit = 24;
            _input.lineType = InputField.LineType.SingleLine;

            // Deliberately NO auto-confirm on onEndEdit: on touch it fires on the pointer-DOWN that
            // deselects the field — i.e. also when tapping the Cancel button — which would commit the
            // name before the Cancel click lands. The on-screen buttons below are the touch path (#408).
            _keysHint = UiKit.AddText(root, x + 24, y + 122, w - 48, 24, L("ui.beacon.confirm") + " — Enter   ·   " + L("ui.beacon.cancel") + " — Esc",
                18, UiKit.CyanDim, TextAnchor.MiddleLeft);
            UiKit.FitLabelSingleLine(_keysHint, w - 48, 12, 18);

            // On-screen Confirm/Cancel: the only way to close the modal without a physical keyboard —
            // while it is open every touch control is hidden, so it must be self-sufficient (#408). #3662: Confirm is the
            // one primary action and the pad's first stop (the field is skipped); Cancel steps back quietly.
            UiKit.AddTierButton(root, x + 24, y + 158, (w - 60f) * 0.5f, 52, L("ui.beacon.confirm"), Confirm, ButtonTier.Primary);
            UiKit.AddTierButton(root, x + 36 + (w - 60f) * 0.5f, y + 158, (w - 60f) * 0.5f, 52, L("ui.beacon.cancel"), () =>
            {
                ConsumeMenuInput();
                Close();
            }, ButtonTier.Quiet, "btn_back");

            // #2717: the resident list, a wider panel right under the card (two header lines, then one line per person).
            // #2775: a base holds up to 32 people now, more than the panel shows at once — the text sits in a scroll list
            // (mouse wheel, and a scrollbar that appears only when the list is longer than the panel).
            // #4901: the switch for the residents stands under the list.
            const float infoW = 760f, infoH = 300f, switchH = 44f;
            var infoPanel = UiKit.AddDialogPanel(root, (1920f - infoW) * 0.5f, y + h + 12f, infoW, infoH + switchH + 8f);
            _infoPanel = infoPanel.gameObject;
            var list = UiKit.ScrollList(infoPanel, 12f, 12f, infoW - 24f, infoH - 24f, 0f);
            _infoScroll = list.parent.GetComponent<ScrollRect>();
            var row = new GameObject("ResidentText", typeof(RectTransform));
            row.transform.SetParent(list, false);
            _infoRow = row.AddComponent<LayoutElement>();
            _info = UiKit.AddText(row.transform, 8f, 4f, InfoTextW, 40f, string.Empty, 18, UiKit.TextCol, TextAnchor.UpperLeft);
            _info.horizontalOverflow = HorizontalWrapMode.Wrap;
            _info.verticalOverflow = VerticalWrapMode.Overflow;
            _residentsSwitch = UiKit.AddTierButton(infoPanel, 12f, infoH - 4f, infoW - 24f, switchH, L("ui.base.res_switch_off"), SwitchResidents,
                ButtonTier.Secondary);
            _infoPanel.SetActive(false);

            BuildYieldStrip(root, y); // #2999: above the card
        }
    }
}
