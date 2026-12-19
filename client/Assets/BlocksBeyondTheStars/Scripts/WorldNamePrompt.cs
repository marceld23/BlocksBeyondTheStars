// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The question in front of a saved world that would start under a new player name (#4495). The server knows a player
    /// only by name, so a world played as "Layex" and opened as "Drayeck" silently gave "Drayeck" a fresh character — home
    /// planet, starter kit — and the player thought the progress was gone. When the world has players this install may
    /// continue (<see cref="WorldPlayerNames"/>) and none of them carries the current name, this asks first: continue as one
    /// of them (the profile name switches to it), start over under the new name, or go back.
    /// </summary>
    internal sealed class WorldNamePrompt : MonoBehaviour
    {
        /// <summary>The most "continue as" buttons the dialog shows; a world played on one computer rarely has more.</summary>
        private const int MaxOffers = 3;

        private AppShell _shell;
        private System.Action _start;

        /// <summary>Runs <paramref name="start"/> at once when the saved world <paramref name="worldName"/> has a player of the
        /// current name, or none this install could continue; otherwise asks first. The dialog is built on demand, after every
        /// other widget of the screen, so it draws and takes clicks on top.</summary>
        public static void StartOrAsk(AppShell shell, Transform root, string worldName, System.Action start)
        {
            var offers = WorldPlayerNames.NamesToOffer(Path.Combine(LocalServerLauncher.SavesRoot, worldName), shell.PlayerName,
                shell.Settings.PlayerToken ?? string.Empty);
            if (offers.Count == 0)
            {
                start();
                return;
            }

            Open(shell, root, worldName, offers, start);
        }

        private static void Open(AppShell shell, Transform root, string worldName, IReadOnlyList<string> offers, System.Action start)
        {
            int shown = Mathf.Min(offers.Count, MaxOffers);
            float h = 330f + shown * 70f;
            var (overlay, panel) = UiKit.AddModalOverlay(root, 460f, (1080f - h) / 2f, 1000f, h);
            var prompt = overlay.AddComponent<WorldNamePrompt>();
            prompt._shell = shell;
            prompt._start = start;

            string name = shell.PlayerName;
            UiKit.AddText(panel, 30f, 22f, 940f, 40f, shell.L("ui.worldname.title"), 26, UiKit.Cyan, TextAnchor.MiddleCenter, FontStyle.Bold);
            string body = shell.L("ui.worldname.body").Replace("{world}", worldName).Replace("{name}", name);
            UiKit.AddText(panel, 40f, 76f, 920f, 150f, body, 20, UiKit.TextCol, TextAnchor.MiddleCenter).horizontalOverflow = HorizontalWrapMode.Wrap;

            float y = 240f;
            for (int i = 0; i < shown; i++)
            {
                string existing = offers[i];
                var button = UiKit.AddTierButton(panel, 40f, y, 920f, 58f, shell.L("ui.worldname.continue_as").Replace("{name}", existing),
                    () => prompt.ContinueAs(existing), ButtonTier.Primary, "btn_continue");
                UiKit.FitLabelSingleLine(button.GetComponentInChildren<Text>(), 820f, 14, 22);
                y += 70f;
            }

            var fresh = UiKit.AddButton(panel, 40f, y + 10f, 560f, 58f, shell.L("ui.worldname.start_new").Replace("{name}", name),
                prompt.StartNew, "btn_new");
            UiKit.FitLabelSingleLine(fresh.GetComponentInChildren<Text>(), 470f, 14, 22);
            UiKit.AddButton(panel, 620f, y + 10f, 340f, 58f, shell.L("ui.menu.back"), prompt.Close, "btn_exit");
            UiKit.OpenModal(overlay);
        }

        /// <summary>Plays as a player the world already has: the profile name becomes that name — the same identity the menu's
        /// name field would set — and the world starts.</summary>
        private void ContinueAs(string existing)
        {
            _shell.PlayerName = existing;
            _shell.Settings.PlayerName = existing; // remember the identity across sessions, like the menu's name field
            _shell.Settings.Save();
            Launch();
        }

        private void StartNew() => Launch();

        private void Launch()
        {
            var start = _start;
            Destroy(gameObject);
            start?.Invoke();
        }

        private void Close() => Destroy(gameObject);
    }
}
