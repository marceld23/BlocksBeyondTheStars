// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.Minigames;
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The in-game Arcade screen — the player's personal collection of minigames downloaded from data cubes.
    /// A left rail lists the games they own (with the local personal best); picking one runs it in the native
    /// <see cref="MinigameHostUI"/> on the right. Locked games aren't listed — you find them out in the world.
    /// Highscores are local-only (no leaderboard).
    /// </summary>
    public sealed class ArcadeUI : MonoBehaviour
    {
        public GameBootstrap Game;
        public GameMenu Menu;
        public ClientSettings Settings;

        private const float W = 1920f, H = 1080f;
        private const float RegionX = 360f, RegionY = 96f, RegionW = W - RegionX - 40f, RegionH = H - 130f;

        private Canvas _canvas;
        private RectTransform _root;
        private RectTransform _rail;
        private GameObject _placeholder;
        private GameObject _emptyState;
        private GameObject _brokenState;
        private MinigameCatalog _catalog;
        private MinigameHostUI _native;
        private bool _built;

        private void EnsureBuilt()
        {
            if (_built) return;
            _catalog = MinigameCatalog.Load();

            _canvas = UiKit.CreateCanvas("ArcadeUI");
            _canvas.sortingOrder = 55;
            UiNav.Enable(_canvas.gameObject); // pad: stick walks the cabinets, A starts one (#1198)
            // The backdrop covers a screen of any shape, and the cabinet with its fixed play region sits in the middle of it.
            _root = UiKit.AddScreenFill(_canvas.transform, UiKit.SolidSprite, new Color(0.02f, 0.04f, 0.08f, 0.96f)).rectTransform;
            UiKit.AddLogo(_root, 40, 18, 520, 44, L("ui.arcade.title"), 26);
            UiKit.AddButton(_root, W - 360, 26, 180, 46, L("ui.action.back_menu"), () => Menu?.CloseBrowser());
            UiKit.AddButton(_root, W - 170, 26, 130, 46, L("ui.action.close"), () => Menu?.CloseFromUi());

            // Collection rail (left) — scrollable, since the unlocked-game list can exceed the panel height.
            UiKit.AddPanel(_root, 40, RegionY, 300, RegionH, new Color(0.05f, 0.09f, 0.15f, 0.95f));
            UiKit.AddText(_root, 56, RegionY + 8, 270, 30, L("ui.arcade.collection"), 16, UiKit.CyanDim, TextAnchor.MiddleLeft, FontStyle.Bold);
            _rail = MakeScroll(_root, 50, RegionY + 44, 290, RegionH - 52);

            // Play region (right).
            UiKit.AddPanel(_root, RegionX, RegionY, RegionW, RegionH, new Color(0.03f, 0.06f, 0.11f, 0.96f));
            _placeholder = BuildText("ArcadePlaceholder", L("ui.browser.unavailable_title"), L("ui.browser.unavailable_body"));
            _emptyState = BuildText("ArcadeEmpty", L("ui.arcade.empty_title"), HudUi.ExpandKeyTokens(Game?.Localizer, L("ui.arcade.empty_body"))); // "press {key:Interact}" (#2502)
            _brokenState = BuildText("ArcadeBroken", L("ui.arcade.broken_title"), L("ui.arcade.broken_body"));
            _canvas.enabled = false; // first Show() enables it + runs OnOpen()
            _built = true;
        }

        private GameObject BuildText(string name, string title, string body)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(_root, false);
            UiKit.Place(go, RegionX, RegionY, RegionW, RegionH);
            UiKit.AddText(go.transform, 0, RegionH * 0.5f - 70, RegionW, 60, title, 26, UiKit.Cyan, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.AddText(go.transform, 60, RegionH * 0.5f, RegionW - 120, 80, body, 18, UiKit.CyanDim, TextAnchor.MiddleCenter);
            go.SetActive(false);
            return go;
        }

        public void Show()
        {
            EnsureBuilt();
            if (!_canvas.enabled)
            {
                _canvas.enabled = true;
                RebuildRail();
                OnOpen();
                UiKit.TransitionIn(_canvas.gameObject);
            }
        }

        public void Hide()
        {
            if (!_built || !_canvas.enabled) return;
            _canvas.enabled = false;
            _native?.Stop();
            MachineGame = string.Empty; // #4197: the machine's game is only on the rail while its screen is up
        }

        /// <summary>#4197: the game of the arcade machine the player started (a catalogue key) — listed first on the rail and
        /// played at once, whether or not its data cube is owned; "" when the Arcade was opened from the menu. Set before the
        /// screen opens (<see cref="GameMenu.OpenArcadeMachine"/>), cleared when it closes.</summary>
        public string MachineGame { get; set; } = string.Empty;

        private List<MinigameCatalog.Entry> Owned()
        {
            var list = new List<MinigameCatalog.Entry>();
            if (_catalog == null || Game == null) return list;
            var machine = string.IsNullOrEmpty(MachineGame) ? null : _catalog.Find(MachineGame);
            if (machine != null) list.Add(machine); // #4197: the machine's game first
            foreach (var e in _catalog.Games)
            {
                if (e != machine && Game.UnlockedGames.Contains(e.key)) list.Add(e);
            }

            return list;
        }

        private void RebuildRail()
        {
            for (int i = _rail.childCount - 1; i >= 0; i--) Destroy(_rail.GetChild(i).gameObject);

            var owned = Owned();
            float y = 0f;
            foreach (var e in owned)
            {
                string key = e.key;
                int best = Settings != null ? Settings.GetMinigameBest(key) : 0;
                // Two-line entry: title on top, personal best on its own line below — so long (German) titles
                // and the highscore both fit the 270px frame instead of being crammed onto one shrunk line.
                string title = (string.IsNullOrEmpty(e.icon) ? "" : e.icon + "  ") + L(e.titleKey);
                bool machineOnly = key == MachineGame && !Game.UnlockedGames.Contains(key); // #4197: not in the collection
                string hs = best > 0 ? "★ " + best : machineOnly ? L("ui.arcade.at_machine") : L("ui.arcade.no_record");
                var btn = UiKit.AddButton(_rail, 0, y, 270, 64, string.Empty, () => PlayGame(key));
                var titleText = UiKit.AddText(btn.transform, 18, 7, 244, 30, title, 17, UiKit.TextCol, TextAnchor.LowerLeft, FontStyle.Bold);
                UiKit.FitLabelSingleLine(titleText, 244, 12, 17); // #4069: "Décodeur de glyphes extraterrestres" stays in its button
                UiKit.AddText(btn.transform, 18, 37, 244, 20, hs, 13,
                    best > 0 ? UiKit.Cyan : UiKit.CyanDim, TextAnchor.UpperLeft);
                y += 72f;
            }
            // Size the scroll content so it scrolls when taller than the viewport, and reset to the top.
            float viewportH = _rail.parent is RectTransform vp ? vp.rect.height : 0f;
            _rail.sizeDelta = new Vector2(_rail.sizeDelta.x, Mathf.Max(y + 8f, viewportH));
            _rail.anchoredPosition = new Vector2(_rail.anchoredPosition.x, 0f);
            if (_rail.parent != null && _rail.parent.GetComponent<ScrollRect>() is { } sr) sr.velocity = Vector2.zero;
        }

        /// <summary>Builds a vertical scroll view (viewport mask + a thin cyan scrollbar) and returns its content
        /// RectTransform (top-left anchored, so UiKit.Place lays children out from the top).</summary>
        private static RectTransform MakeScroll(Transform parent, float x, float y, float w, float h)
        {
            var viewGo = new GameObject("Scroll", typeof(RectTransform));
            viewGo.transform.SetParent(parent, false);
            UiKit.Place(viewGo, x, y, w, h);
            var sr = viewGo.AddComponent<ScrollRect>();
            sr.horizontal = false; sr.vertical = true; sr.scrollSensitivity = 32f; sr.movementType = ScrollRect.MovementType.Clamped;
            viewGo.AddComponent<RectMask2D>();

            var content = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>();
            content.SetParent(viewGo.transform, false);
            content.anchorMin = new Vector2(0f, 1f); content.anchorMax = new Vector2(0f, 1f); content.pivot = new Vector2(0f, 1f);
            content.sizeDelta = new Vector2(w, h); content.anchoredPosition = Vector2.zero;
            sr.content = content; sr.viewport = (RectTransform)viewGo.transform;
            UiKit.AddInlineScrollbar(sr, 7f);
            return content;
        }

        private void OnOpen()
        {
            var owned = Owned();
            if (owned.Count == 0)
            {
                _placeholder.SetActive(false);
                // A broken catalogue also yields zero owned games, but the cause — and the fix the player needs
                // — is different: "content failed to load" (retry/reinstall), not "go find data cubes" (#425 N13).
                bool broken = _catalog == null || _catalog.Broken;
                _emptyState.SetActive(!broken);
                _brokenState.SetActive(broken);
                return;
            }

            _emptyState.SetActive(false);
            _brokenState.SetActive(false);
            PlayGame(owned[0].key); // open the first owned game by default
        }

        /// <summary>Creates (once) the native minigame host that runs the C# games in the play region, wiring its
        /// result handler to the local-highscore + knowledge path (record best locally, report every completed
        /// run to the server).</summary>
        private void EnsureNative()
        {
            if (_native != null) return;
            var go = new GameObject("MinigameHost", typeof(RectTransform));
            _native = go.AddComponent<MinigameHostUI>();
            _native.Game = Game;
            _native.OnReport = (k, score, rating, completed) =>
            {
                bool newBest = Settings != null && Settings.RecordMinigameScore(k, score);
                if (newBest) Settings.Save();
                // Report EVERY completed run, not only a new personal best (#1069). The local best is per install
                // and per game key, while the server's star ledger (#767) is per player and per world — gating on
                // the local best meant a game mastered in one world never paid knowledge in the next world, on a
                // friend's LAN server, or for a second player on the same PC. The server dedupes per star, so a
                // replay that earns nothing new is a no-op there.
                if (completed) Game?.Network?.SendMinigameResult(k, score, rating, completed);
                RebuildRail(); // refresh the rail's "★ best" line
            };
            _native.Mount(_root, RegionX, RegionY, RegionW, RegionH);
        }

        private void PlayGame(string key)
        {
            var e = _catalog?.Find(key);
            if (e == null) return;

            // Every catalogue game runs in the native C# host (no UWB). The placeholder remains only as a guard
            // for the impossible case of a catalogue key missing from the registry.
            if (!MinigameRegistry.Has(key))
            {
                _placeholder.SetActive(true);
                return;
            }

            EnsureNative();
            _placeholder.SetActive(false);
            _emptyState.SetActive(false);
            _brokenState.SetActive(false);
            _native.Play(MinigameRegistry.Create(key), Settings != null ? Settings.GetMinigameBest(key) : 0, L);
        }

        private string L(string key) => Game?.Localizer?.Get(key) ?? key;

        private void OnDestroy()
        {
            if (_canvas != null) Destroy(_canvas.gameObject);
        }
    }
}
