// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// A browser asks before it closes the page while a player is in a world (#4794): Ctrl+W, a swipe back or a slip on the ×
    /// ended a flight without a word. The page asks (<c>beforeunload</c> in the WebGL template's index.html, the browser's own
    /// words); this only tells it when: from the join until the connection or the world is gone. Elsewhere it does nothing.
    /// </summary>
    public sealed class PageCloseGuard : MonoBehaviour
    {
        /// <summary>Watches over this world; goes with it.</summary>
        public static void Watch(GameBootstrap game)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            game.gameObject.AddComponent<PageCloseGuard>();
            game.Network.JoinAccepted += _ => BbsPageCloseSet(1);
            game.Network.Disconnected += () => BbsPageCloseSet(0);
#endif
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        private void OnDestroy() => BbsPageCloseSet(0); // the player left the world: that is no lost connection

        [DllImport("__Internal")]
        private static extern void BbsPageCloseSet(int inWorld);
#endif
    }
}
