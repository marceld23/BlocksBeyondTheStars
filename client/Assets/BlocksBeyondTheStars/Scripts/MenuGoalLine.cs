// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The current goal in the head of the Tab menu (#4839): the objective line of the HUD, which the menu covers, at a place of
    /// its own in the title row — between "Ship Interface" and the credits, on every tab. It is text only: nothing to click, no
    /// stop for the pad, and it takes no touch from anything. It says what the HUD says, also when the player turned the VEGA hints off
    /// and the HUD is empty.
    /// </summary>
    public sealed class MenuGoalLine : MonoBehaviour
    {
        // In the menu's 1920-wide reference space: the longest translated title ends before X, the credits start at 1122.
        public const float X = 430f;
        public const float Width = 676f;

        private const float LookEverySeconds = 0.25f;

        private GameBootstrap _game;
        private Text _text;
        private Image _back;
        private Canvas _menu;
        private float _lookAt;

        public static void Add(Transform root, GameBootstrap game, float y, float height)
        {
            var back = UiKit.AddPanel(root, X, y, Width, height, UiKit.SlotIdle);
            var text = UiKit.AddText(back.transform, 14f, 1f, Width - 28f, height - 2f, string.Empty, 18, UiKit.Cyan, TextAnchor.MiddleLeft);
            UiKit.FitLabel(text, 13, 18); // two lines where one is too short
            text.raycastTarget = false;
            var line = back.gameObject.AddComponent<MenuGoalLine>();
            line._game = game;
            line._text = text;
            line._back = back;
            line._menu = root.GetComponentInParent<Canvas>(true);
            line.Show();
        }

        private void Update()
        {
            if (_menu != null && !_menu.enabled)
            {
                return; // the closed menu only switches its canvas off
            }

            if (Time.unscaledTime >= _lookAt)
            {
                _lookAt = Time.unscaledTime + LookEverySeconds;
                Show();
            }
        }

        private void Show()
        {
            var vega = _game != null ? _game.Views.Vega : null;
            string goal = vega != null ? vega.ObjectiveLine() : string.Empty;
            if (_text.text != goal)
            {
                _text.text = goal;
            }

            _back.enabled = goal.Length > 0;
        }
    }
}
