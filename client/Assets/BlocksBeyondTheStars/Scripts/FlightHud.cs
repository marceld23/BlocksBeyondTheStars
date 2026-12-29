// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Localization;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The sign in front of the landing line: a shape, so the colour never says it alone.</summary>
    public enum FlightSymbol : byte
    {
        None,

        /// <summary>The answer is on its way.</summary>
        Wait,

        /// <summary>Good ground.</summary>
        Check,

        /// <summary>Good with the legs out.</summary>
        Legs,

        /// <summary>No landing here.</summary>
        Cross,

        /// <summary>A landing pad.</summary>
        Pad,
    }

    /// <summary>
    /// What a pilot over a planet reads (#4794): the height over the ground, the speed, the line about landing and one line with the
    /// keys. Its canvas stays switched on, because the pad list and the rings of the flight hang on it too; behind a menu only the
    /// display's own group goes. Nothing in it pulses or flashes.
    /// </summary>
    public sealed partial class FlightHud : MonoBehaviour
    {
        private const float HoverSpeed = 1f;      // slower than this reads as hovering
        private const float FullHintSeconds = 60f; // so long the full line of keys stays when the player wants it

        public GameBootstrap Game;

        private Canvas _canvas;
        private float _flown;
        private int _lineFrame = -1;
        private FlightSymbol _symbol;
        private string _lineText = string.Empty;
        private Localizer _readingsLoc;
        private int _heightShown = -1;
        private int _speedShown = -1;
        private string _hintText;
        private (InputDeviceKind Device, bool Short, bool Off, Localizer Loc, (ClientSettings, int, PadGlyphSet, bool) Stamp) _hintKey;

        /// <summary>The canvas other parts of the flight's display hang on, null while there is none.</summary>
        public Transform Root => _canvas != null ? _canvas.transform : null;

        /// <summary>The line about landing for this frame.</summary>
        public void LandingLine(FlightSymbol symbol, string text)
        {
            _lineFrame = Time.frameCount;
            _symbol = symbol;
            _lineText = text ?? string.Empty;
        }

        private void Start()
        {
            _canvas = UiKit.CreateCanvas("FlightHud");
            _canvas.sortingOrder = 11;
            Build(_canvas.transform);
        }

        private void OnDestroy()
        {
            if (_canvas != null)
            {
                Destroy(_canvas.gameObject);
            }
        }

        // Late, so that the flight has moved and said its line.
        private void LateUpdate()
        {
            bool show = Game != null && Game.Airborne && !Game.MenuOpen && !GameBootstrap.HudHidden && Game.Localizer != null;
            if (_group.activeSelf != show)
            {
                _group.SetActive(show);
            }

            if (!show)
            {
                return;
            }

            _flown += Time.deltaTime;
            Arrange();
            ShowReadings(Game.Views.AirFlight, Game.Localizer);
            ShowHint(Game.Localizer);
            bool line = _lineFrame >= Time.frameCount - 1 && _lineText.Length > 0;
            ShowLine(line ? _symbol : FlightSymbol.None, line ? _lineText : string.Empty);
        }

        private void ShowReadings(AtmosphereFlight flight, Localizer loc)
        {
            float metres = flight != null ? Mathf.Max(0f, flight.HeightOverGround) : 0f;
            float speed = flight != null ? flight.Speed : 0f;
            PointAt(metres);
            int height = Mathf.RoundToInt(metres), pace = speed < HoverSpeed ? 0 : Mathf.RoundToInt(speed);
            bool newWords = !ReferenceEquals(loc, _readingsLoc);
            _readingsLoc = loc;
            if (newWords || height != _heightShown)
            {
                _heightShown = height;
                _height.text = string.Format(loc.Get("ui.air.height"), height);
            }

            if (newWords || pace != _speedShown)
            {
                _speedShown = pace;
                _speed.text = pace == 0 ? loc.Get("ui.air.hover") : string.Format(loc.Get("ui.air.speed"), pace);
            }
        }

        /// <summary>The keys, bottom right: the short line, or for the first minute in the air the full one if the player set it. None
        /// with the line switched off, and none on touch, where the buttons carry their names.</summary>
        private void ShowHint(Localizer loc)
        {
            int mode = Game.Settings != null ? Game.Settings.ControlsHintMode : ClientSettings.ControlsHintShort;
            var device = InputMap.ActiveDevice;
            var key = (device, mode == ClientSettings.ControlsHintShort || _flown >= FullHintSeconds,
                mode == ClientSettings.ControlsHintOff || device == InputDeviceKind.Touch, loc, HudUi.GlyphStamp);
            if (_hintText != null && key.Equals(_hintKey))
            {
                return;
            }

            _hintKey = key;
            _hintText = _hintKey.Off ? string.Empty
                : device == InputDeviceKind.Gamepad ? HudUi.PadLine(loc, _hintKey.Short ? "ui.air.hint_short_pad" : "ui.air.hint_pad")
                : HudUi.ExpandKeyTokens(loc, loc.Get(_hintKey.Short ? "ui.air.hint_short" : "ui.air.hint"));
            _hint.text = _hintText;
        }
    }
}
