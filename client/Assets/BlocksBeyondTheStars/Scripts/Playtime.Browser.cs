// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#else
using System.IO;
#endif
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Where <see cref="Playtime"/> keeps its records, per platform. Desktop: the files of <see cref="PlaytimeFileStore"/>
    /// under <c>AppPaths.Root/playtime</c>. Browser: <c>localStorage</c> through <c>Plugins/BbsPlaytime.jslib</c> (the IDBFS
    /// files are only durable after a sync), and the page-hide beacon that reports the session when the tab goes away —
    /// armed with the report address and the seconds on every save. Nothing desktop-only is referenced in the browser
    /// branch and no jslib function outside it.
    /// </summary>
    public static partial class Playtime
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern string BbsPlaytimeRead(string key);

        [DllImport("__Internal")]
        private static extern int BbsPlaytimeWrite(string key, string text);

        [DllImport("__Internal")]
        private static extern void BbsPlaytimeRemove(string key);

        [DllImport("__Internal")]
        private static extern void BbsPlaytimeArm(string url, int seconds);

        [DllImport("__Internal")]
        private static extern void BbsPlaytimeDisarm();

        [DllImport("__Internal")]
        private static extern int BbsPlaytimeTakeSegmentReset();

        private static float _nextSegmentPollAt;

        /// <summary>The browser's records in <c>localStorage</c>; the jslib swallows a blocked storage (third-party iframe).</summary>
        private sealed class BrowserStore : IPlaytimeStore
        {
            private static string Key(PlaytimeSlot slot)
                => slot == PlaytimeSlot.Session ? PlaytimeRules.BrowserSessionKey : PlaytimeRules.BrowserPendingKey;

            public string Read(PlaytimeSlot slot)
            {
                try
                {
                    string text = BbsPlaytimeRead(Key(slot));
                    return string.IsNullOrEmpty(text) ? null : text;
                }
                catch (System.Exception)
                {
                    return null;
                }
            }

            public bool Write(PlaytimeSlot slot, string text)
            {
                try
                {
                    return BbsPlaytimeWrite(Key(slot), text ?? string.Empty) == 1;
                }
                catch (System.Exception)
                {
                    return false;
                }
            }

            public void Delete(PlaytimeSlot slot)
            {
                try
                {
                    BbsPlaytimeRemove(Key(slot));
                }
                catch (System.Exception)
                {
                    // a blocked storage has nothing to delete
                }
            }
        }

        private static IPlaytimeStore CreateStore() => new BrowserStore();

        /// <summary>Hands the page the report address and the seconds so far (only while the report is on).</summary>
        private static void ArmBrowser()
        {
            if (_session == null || !_session.Enabled || _session.Ended || _reportBase.Length == 0)
            {
                return;
            }

            try
            {
                BbsPlaytimeArm(_reportBase, _session.Seconds(Now));
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[Playtime] Could not arm the page report: {e.Message}");
            }
        }

        private static void DisarmBrowser()
        {
            try
            {
                BbsPlaytimeDisarm();
            }
            catch (System.Exception)
            {
                // nothing armed, nothing to undo
            }
        }

        /// <summary>Once a second: the page came back from the back/forward cache — its earlier part was reported when it
        /// went away, so the count starts from 0 again.</summary>
        private static void PollBrowserSegment()
        {
            if (Now < _nextSegmentPollAt)
            {
                return;
            }

            _nextSegmentPollAt = Now + 1f;
            try
            {
                if (BbsPlaytimeTakeSegmentReset() == 1)
                {
                    _session.RestartSegment(Now);
                    ArmBrowser();
                }
            }
            catch (System.Exception)
            {
                // no page bridge: the count simply runs on
            }
        }
#else
        private static IPlaytimeStore CreateStore() => new PlaytimeFileStore(Path.Combine(AppPaths.Root, "playtime"));

        private static void ArmBrowser()
        {
        }

        private static void DisarmBrowser()
        {
        }

        private static void PollBrowserSegment()
        {
        }
#endif
    }
}
