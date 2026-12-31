// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.Core;
using TMPro;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>#4894: the nearest mission board on the compass, while the player walks in or near a settlement: the board's
    /// symbol, and its name with the distance on the waypoint's row as long as no waypoint is set. It sits on the dial and
    /// rests with it.</summary>
    public sealed class HudCompassBoard : MonoBehaviour
    {
        private HudUi _hud;
        private RectTransform _blip;
        private TMP_Text _caption;
        private int _shown = -1;
        private object _shownIn; // the language of the caption

        /// <summary>Puts it on the dial and returns its caption, for the plate behind the dial's lines.</summary>
        internal static TMP_Text Add(HudUi hud, GameObject dial)
        {
            var board = dial.AddComponent<HudCompassBoard>();
            board._hud = hud;
            board._blip = HudUi.Blip(dial.transform, WorldMap.MissionBoardCol, 15f, MapSymbols.MissionBoardIcon);
            board._blip.gameObject.SetActive(false);
            board._caption = UiText.Add(dial.transform, -10, HudRightColumn.CaptionY(1), 140, HudRightColumn.CaptionRowH, string.Empty, 14,
                WorldMap.MissionBoardCol, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiText.Style(board._caption, UiText.Look.Outline);
            UiText.Fit(board._caption);
            return board._caption;
        }

        private void LateUpdate()
        {
            var game = _hud != null ? _hud.Game : null;
            if (game == null)
            {
                return;
            }

            var at = game.PlayerPosition;
            var board = MissionBoardMarks.Nearest(game.MissionBoards, at.x, at.z, game.Circumference);
            _hud.PlaceBlip(_blip, board != null, board != null ? new Vector3(board.X, board.Y, board.Z) : Vector3.zero, HudUi.CompassBlipRadius, out float distance);

            int metres = board != null && !game.Waypoint.HasValue ? Mathf.RoundToInt(distance) : -1;
            if (metres != _shown || !ReferenceEquals(_shownIn, game.Localizer))
            {
                _shown = metres;
                _shownIn = game.Localizer;
                _caption.text = metres >= 0 ? $"{_hud.CompassLabel(MissionBoardMarks.NameKey, "Mission Board")} {metres} m" : string.Empty;
            }
        }
    }
}
