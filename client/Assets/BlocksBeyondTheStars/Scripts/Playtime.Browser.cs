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
    /// files are only durable after a sync), and the page's beacons — armed with the report address and the seconds on
    /// every save — that report the session when the page is hidden, frozen or goes away, and on the interim cadence this
    /// class drives while it is visible (#4474). The page holds what the inbox already has and sends later reports as
    /// corrections (<c>r=</c>, #4475); it ends a session hidden for longer than
    /// <see cref="PlaytimeRules.BrowserLongHideSeconds"/> and starts a new one when it shows again (#4476). Nothing
    /// desktop-only is referenced in the browser branch and no jslib function outside it.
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

        [DllImport("__Internal")]
        private static extern int BbsPlaytimeReport();

        private static float _nextSegmentPollAt;
        private static int _nextLiveReport = PlaytimeRules.FirstLiveReportSeconds;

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

        /// <summary>Once a second: the page started a new session — it came back from the back/forward cache (its earlier
        /// part was reported when it went away) or showed again after more than
        /// <see cref="PlaytimeRules.BrowserLongHideSeconds"/> hidden — so the count starts from 0 again.</summary>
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
                    _nextLiveReport = PlaytimeRules.FirstLiveReportSeconds;
                    ArmBrowser();
                }
            }
            catch (System.Exception)
            {
                // no page bridge: the count simply runs on
            }
        }

        /// <summary>The interim report while the page is visible, on the cadence of <see cref="PlaytimeRules.NextLiveReport"/>
        /// (#4474): the page sends it (with <c>r=</c> after the first) and keeps what the inbox holds; a hidden page or
        /// nothing new sends nothing, and the next one is tried at the next step. Unity asks a second after the step
        /// (<see cref="PlaytimeRules.LiveReportDue"/>), so the page's own clock, up to a second behind, has reached it.</summary>
        private static void ReportBrowserLive()
        {
            if (_reportBase.Length == 0)
            {
                return;
            }

            int seconds = _session.Seconds(Now);
            if (!PlaytimeRules.LiveReportDue(seconds, _nextLiveReport))
            {
                return;
            }

            _nextLiveReport = PlaytimeRules.NextLiveReport(seconds);
            try
            {
                BbsPlaytimeReport();
            }
            catch (System.Exception)
            {
                // no page bridge: the page still reports when it is hidden or goes away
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

        private static void ReportBrowserLive()
        {
        }
#endif
    }
}
