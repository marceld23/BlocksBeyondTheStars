// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The pad the player chose in the list.</summary>
    public struct PadPick
    {
        public string BodyId;

        /// <summary>A base's pad, named by its cell instead of <see cref="PadIndex"/>.</summary>
        public bool IsBase;

        public int PadIndex;
        public int CellX, CellY, CellZ;

        /// <summary>The world X of the pad: it tells the time of day there.</summary>
        public float X;
    }

    /// <summary>
    /// The map of a body with its landing pads (#4797), for the flight in space and the flight over a planet: the panel while the
    /// list comes, the planet map (LandingPadChooser.Map.cs) with its weather layer (.Weather.cs), the bases' markers and lists
    /// (.BasePads.cs). It only shows and asks — what a choice does is its owner's business. It has no canvas of its own.
    /// </summary>
    public sealed partial class LandingPadChooser : MonoBehaviour
    {
        public GameBootstrap Game;

        private Transform _canvasRoot;
        private string _bodyName;
        private Action<PadPick> _picked;
        private Action _cancelled;
        private Action _flyDown;         // the way down without a pad, null where there is none
        private string _choosePadBody;   // body whose pads are shown (null = closed)
        private float _padRequestAt;     // when the pad list was requested — drives the no-reply timeout (#956)
        private bool _padRequestRetried; // one silent re-request before giving up
        private NetworkClient _heard;    // while the list is open
        private GameObject _padLoadingGo; // #3151: the panel while the pad list is on its way
        private GameObject _landMapGo;   // the planet map with the pads
        private string _landMapBody;     // which body the currently-built land map is for
        private bool _overPlanet;        // opened by the flight over a planet: a menu there, a free cursor alone in space
        private readonly List<(Vector2 center, int index)> _captureFreePads = new List<(Vector2, int)>(); // for the capture cursor

        public bool IsOpen => _choosePadBody != null;

        /// <summary>The body whose pads are shown, empty while closed.</summary>
        public string BodyId => _choosePadBody ?? string.Empty;

        /// <summary>The circumference the last map was drawn with; it stays after the choice, for the time of day at the pad.</summary>
        public int Circumference { get; private set; }

        /// <summary>The map once the list is there, else null (capture).</summary>
        internal GameObject MapPanel => _landMapGo;

        /// <summary>The middles of the free numbered pads on <see cref="MapPanel"/> (capture).</summary>
        internal IReadOnlyList<(Vector2 center, int index)> FreePads => _captureFreePads;

        /// <summary>Shows the pads of a body on this canvas (item 38): asks the server for them and their occupancy;
        /// <paramref name="picked"/> gets the choice, <paramref name="cancelled"/> hears of a close without one. With
        /// <paramref name="flyDown"/> the panel also offers to fly down oneself and land anywhere (LandingPadChooser.FlyDown.cs).</summary>
        public void Open(string bodyId, string bodyName, Transform canvasRoot, Action<PadPick> picked, Action cancelled = null, Action flyDown = null)
        {
            Close();
            _canvasRoot = canvasRoot;
            _bodyName = bodyName;
            _picked = picked;
            _cancelled = cancelled;
            _flyDown = flyDown;
            _overPlanet = Game.Airborne;
            _choosePadBody = bodyId ?? string.Empty;
            _padRequestAt = Time.time;
            _padRequestRetried = false;
            Game.LandingPadBook.ForgetSignals(_choosePadBody); // #4727: the answer brings the ones still unread
            _heard = Game.Network;
            if (_heard != null)
            {
                _heard.WorldLoadProgressReceived += OnWorldLoad;
                _heard.SendRequestLandingPads(_choosePadBody);
            }
        }

        /// <summary>#4797: the server still builds the world whose pads were asked for, so it has not forgotten the list.</summary>
        private void OnWorldLoad(WorldLoadProgress m)
        {
            if (PadListWait.StartsAnew(m.BodyId, m.Failed, _choosePadBody))
            {
                _padRequestAt = Time.time;
            }
        }

        /// <summary>Closes the list without a choice.</summary>
        public void Cancel()
        {
            if (!IsOpen)
            {
                return;
            }

            var cancelled = _cancelled;
            Close();
            cancelled?.Invoke();
        }

        /// <summary>One frame of the open list; its owner calls it, before it asks for its own keys. Esc or pad B backs out, the
        /// list (or its spinner while it comes), the re-request and the give-up when no list arrives, the map with the pads, and
        /// the number keys. The ship holds position meanwhile.</summary>
        internal void Tick()
        {
            if (!IsOpen)
            {
                return;
            }

            // Esc — or pad B (#1043): the land map is stick-navigable, so the pad needs a back-out too.
            if (InputMap.Down(InputAction.UiCancel))
            {
                Game.MarkMenuInputHandled(); // this Esc is consumed — don't also pop the quit prompt (#413 N1)
                if (!CloseBasePadList()) // #3070: an open base's pad list closes first, back to the map
                {
                    Cancel();
                }

                return;
            }

            var pads = Game.LandingPadsBody == _choosePadBody ? Game.LandingPads : null;
            if (pads == null)
            {
                ShowPadLoading(); // #3151: the chooser is there at once, with a spinner, while the list comes
            }

            // #3151: a first approach makes the server search the body's pads first — the waits are PadListWait's.
            // No reply — one silent re-request, then give control back instead of freezing the flight on "Reading
            // landing pads…" forever (#956).
            var wait = pads == null ? PadListWait.Next(Time.time - _padRequestAt, _padRequestRetried) : PadListWaitStep.Wait;
            if (wait == PadListWaitStep.Retry)
            {
                _padRequestRetried = true;
                _padRequestAt = Time.time;
                Game.Network?.SendRequestLandingPads(_choosePadBody);
            }
            else if (wait == PadListWaitStep.GiveUp)
            {
                Game.ShowMessage(Loc("ui.space.pad_timeout", "No landing data from the server - please try again."));
                Cancel();
                return;
            }

            if (pads != null)
            {
                ShowPadMapKeys(pads);
            }
        }

        /// <summary>The choice of a numbered pad: a click on its marker, its number key, the capture.</summary>
        internal void LandOnPad(int padIndex) => Pick(new PadPick { BodyId = _choosePadBody, PadIndex = padIndex, X = PadX(padIndex) });

        /// <summary>Finds a star-map body by id (the active system is searched too), or null.
        /// <paramref name="systemName"/> carries the owning system's name for the flora location key.</summary>
        internal static NetBody FindStarMapBody(GameBootstrap game, string bodyId, out string systemName)
        {
            systemName = string.Empty;
            var map = game?.StarMap;
            if (map?.Systems == null || string.IsNullOrEmpty(bodyId))
            {
                return null;
            }

            foreach (var sys in map.Systems)
            {
                foreach (var b in sys.Bodies)
                {
                    if (b.Id == bodyId)
                    {
                        systemName = sys.Name;
                        return b;
                    }
                }
            }

            return null;
        }

        /// <summary>The chooser is gone before its owner hears of the choice.</summary>
        private void Pick(PadPick pick)
        {
            if (!IsOpen)
            {
                return;
            }

            var picked = _picked;
            Close();
            picked?.Invoke(pick);
        }

        private void Close()
        {
            if (_heard != null)
            {
                _heard.WorldLoadProgressReceived -= OnWorldLoad;
                _heard = null;
            }

            _choosePadBody = null;
            _picked = null;
            _cancelled = null;
            _flyDown = null;
            HideLandMap();
        }

        /// <summary>Shows the planet map with the landing pads on it; the player clicks a free pad to touch down there.
        /// Number keys 1–9 mirror clicking, for keyboard players.</summary>
        private void ShowPadMapKeys(NetLandingPad[] pads)
        {
            ShowLandMap(pads);
            RefreshLandWeather(force: false); // #2176: the weather layer follows the server's snapshots
            for (int i = 0; i < pads.Length && i < 9; i++)
            {
                // #999: key N selects the pad LABELLED N (Index + 1), not array slot N — today the
                // server sends pads in index order so both agree, but any reordered/filtered list
                // would silently land the ship on the wrong pad.
                // #3070: base pads (Index -1, addressed by their cell) never take a number key.
                var pad = Array.Find(pads, p => !p.Base && p.Index == i);
                if (pad != null && _basePadListGo == null
                    && (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i)) && !pad.Occupied)
                {
                    LandOnPad(pad.Index);
                    break;
                }
            }
        }

        /// <summary>#3151: the chooser opens AT ONCE — its panel with the body's name, a spinner and what is happening — until
        /// the pad list is there and the map replaces it. A first approach to a world makes the server search its pads first
        /// (seconds on a slow machine); the old one-line flight hint was easy to miss, so it looked as if E did nothing.</summary>
        private void ShowPadLoading()
        {
            if (_padLoadingGo != null || _landMapGo != null)
            {
                return;
            }

            HoldCursor(); // the Cancel button wants the cursor, as the map does
            const float pw = 560f, ph = 230f;
            float px = (UiKit.HudRefW - pw) * 0.5f, py = (UiKit.HudRefH - ph) * 0.5f;
            var panel = UiKit.AddPanel(_canvasRoot, px, py, pw, ph, new Color(0.03f, 0.07f, 0.13f, 0.97f));
            panel.raycastTarget = true;
            _padLoadingGo = panel.gameObject;
            MatchCanvas(panel.rectTransform);
            string bodyName = string.IsNullOrEmpty(_bodyName) ? string.Empty : $" — {_bodyName}";
            // #3158: UiKit texts never wrap — the note ran far past the panel's edge as one line. The one-line texts shrink to
            // their width (a long body name), the note wraps and shrinks inside its box.
            var title = UiKit.AddText(panel.transform, 20, 16, pw - 40, 30, TitleText() + bodyName, 20,
                UiKit.Cyan, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.FitLabelSingleLine(title, pw - 40, 13, 20);
            UiKit.AddSpinner(panel.transform, 36, 66, 40);
            var line = UiKit.AddText(panel.transform, 92, 60, pw - 112, 28, Loc("ui.space.pad_loading", "Reading landing pads…"), 17,
                UiKit.TextCol, TextAnchor.MiddleLeft);
            UiKit.FitLabelSingleLine(line, pw - 112, 12, 17);
            var note = UiKit.AddText(panel.transform, 92, 92, pw - 112, 72, Loc("ui.space.pad_loading_hint",
                "On your first approach to a world its landing pads are searched first — that can take a few seconds."), 14,
                UiKit.CyanDim, TextAnchor.UpperLeft);
            UiKit.FitLabel(note, 10, 14);
            AddWaysOut(panel, pw, ph - 56, 40);
            UiNav.Enable(_padLoadingGo); // pad: the Cancel button takes the focus, as the map's buttons do (#1043)
        }

        /// <summary>The panels are laid out for the flight canvas in space. Over a planet the canvas may have another reference size:
        /// there the panel stands in its middle, as big on the screen as in space.</summary>
        private void MatchCanvas(RectTransform panel)
        {
            if (!_overPlanet)
            {
                return;
            }

            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
            panel.anchoredPosition = Vector2.zero;
            var scaler = panel.GetComponentInParent<CanvasScaler>();
            if (scaler != null)
            {
                panel.localScale = Vector3.one * (scaler.referenceResolution.x / UiKit.HudRefW);
            }
        }

        /// <summary>#413: in space the cursor alone comes free, for the flight there holds while the chooser is open. Over a planet the
        /// chooser is a menu like every other: the pilot's keys and the mouse are the player's, and only a menu takes them.</summary>
        private void HoldCursor()
        {
            if (_overPlanet)
            {
                Game.SetMenuOwner(this, true);
            }
            else
            {
                Game.SetCursorOwner(this, true);
            }
        }

        /// <summary>The arbiter locks the cursor again only once no other panel is open (#413).</summary>
        private void ReleaseCursor()
        {
            if (Game != null)
            {
                Game.SetMenuOwner(this, false);
                Game.SetCursorOwner(this, false);
            }
        }

        private string Loc(string key, string fallback) => Game.Localizer != null ? Game.Localizer.Get(key) : fallback;

        /// <summary>The flight over the planet ended under the open list (landed by the server, ship lost, disconnected).</summary>
        private void LateUpdate()
        {
            if (IsOpen && _overPlanet && !Game.Airborne)
            {
                Cancel();
            }
        }

        private void OnDestroy() => Close();
    }
}
