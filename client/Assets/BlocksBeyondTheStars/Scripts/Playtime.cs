// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The anonymous play-time report — how long the program was open, from start to quit, capped at 24 hours — and the
    /// update-restart marker of the start counter. The Unity wiring around the Unity-free <see cref="PlaytimeSession"/> /
    /// <see cref="PlaytimeRules"/> (Client.Core):
    /// <list type="bullet">
    /// <item>start (<see cref="Begin"/>, from <c>AppShell.Awake</c> before the "What's new?" feed builds its address): a
    /// leftover record becomes the pending one; a fresh update quit makes this start an update restart (<c>k=update</c>,
    /// the seconds carry on), any other leftover length rides along with the feed request as <c>ls=</c> and is deleted
    /// once the inbox answered 200/304 (<see cref="FeedAnswered"/>);</item>
    /// <item>while running: <see cref="PlaytimeTracker"/> saves the record every 15 s for five minutes, then every 60 s;</item>
    /// <item>desktop quit: <see cref="PlaytimeTracker"/> holds the quit for at most 1.5 s while it sends
    /// <c>POST /api/playtime</c>; the menu's Quit starts that report early (<see cref="BeginQuitReport"/>), the update
    /// restart sends nothing (<see cref="MarkUpdateQuit"/>);</item>
    /// <item>browser: the page itself reports with <c>navigator.sendBeacon</c> when it is hidden, frozen or goes away,
    /// and on an interim cadence while it is visible; later reports correct the same session (<c>r=</c>), and more than
    /// 30 minutes hidden ends it (Playtime.Browser.cs, <c>Plugins/BbsPlaytime.jslib</c>; #4474–#4476).</item>
    /// </list>
    /// Only for a counted player start (<see cref="WhatsNewSource.SendsCountingParameters"/>: never in the Editor, a dev
    /// build or an unattended run) — otherwise nothing here writes a file or hooks anything. The player's switch
    /// <see cref="ClientSettings.SendPlaytime"/> (<see cref="SetEnabled"/>) stops it at once and deletes the records; it
    /// leaves the start count and the update-restart marker alone.
    /// </summary>
    public static partial class Playtime
    {
        private static PlaytimeSession _session;
        private static PlaytimeTracker _tracker;
        private static string _reportBase = string.Empty;

        /// <summary>This start is the restart of an in-app update (the feed request then carries <c>k=update</c>).</summary>
        public static bool UpdateRestart => _session != null && _session.Start.UpdateRestart;

        /// <summary>An earlier session's length for the feed request's <c>ls=</c> (0 = none, or switched off).</summary>
        public static int LateSeconds => _session != null && _session.Enabled ? _session.Start.LateSeconds : 0;

        private static float Now => Time.realtimeSinceStartup;

        /// <summary>Program start, once, before <c>WhatsNew.BeginFetch</c>: reads what the last run left and starts this
        /// run's record. A no-op for a start that is not counted.</summary>
        public static void Begin(ClientSettings settings)
        {
            if (_session != null || !WhatsNew.CountedStart(out string version, out string word))
            {
                return;
            }

            try
            {
                var store = CreateStore();
                if (store == null)
                {
                    return;
                }

                _reportBase = PlaytimeRules.ReportBaseUrl(WhatsNew.InboxBase(), version, word);
                _session = new PlaytimeSession(store, () => DateTime.UtcNow);
                _session.Begin(settings == null || settings.SendPlaytime, Now);

                var host = new GameObject("Playtime");
                UnityEngine.Object.DontDestroyOnLoad(host);
                _tracker = host.AddComponent<PlaytimeTracker>();
                _tracker.Session = _session;
                _tracker.ReportBase = _reportBase;
                ArmBrowser();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Playtime] Not started: {e.Message}");
            }
        }

        /// <summary>The inbox answered the feed request (<paramref name="responseCode"/>; 0 = no answer): a 200 or 304 has
        /// delivered the late length it carried, so the pending record goes.</summary>
        public static void FeedAnswered(long responseCode)
        {
            if (_session != null && PlaytimeRules.FeedConfirmsLate(responseCode))
            {
                _session.ConfirmLateDelivered();
            }
        }

        /// <summary>The menu's Quit: sends the report now, so it runs while the local world saves. The quit itself still
        /// goes through <c>Application.Quit()</c>, which waits for the rest of the budget at most.</summary>
        public static void BeginQuitReport()
        {
            if (_tracker != null)
            {
                _tracker.BeginQuitReport();
            }
        }

        /// <summary>The in-app update is about to quit and restart the game: the record gets <c>updateQuit</c> and the
        /// final seconds, and no report is sent — the restarted program continues the session.</summary>
        public static void MarkUpdateQuit()
        {
            if (_session != null)
            {
                _session.MarkUpdateQuit(Now);
            }
        }

        /// <summary>The player's switch (<see cref="ClientSettings.SendPlaytime"/>), at once: off deletes the records and
        /// disarms the browser report, on starts saving and arms it again.</summary>
        public static void SetEnabled(bool enabled)
        {
            if (_session == null)
            {
                return;
            }

            _session.SetEnabled(enabled, Now);
            if (enabled)
            {
                ArmBrowser();
            }
            else
            {
                DisarmBrowser();
            }
        }

        /// <summary>Called by <see cref="PlaytimeTracker"/> every frame: the browser's segment check, then the due save
        /// (and the browser's armed seconds with it), then the browser's due interim report.</summary>
        internal static void Tick()
        {
            if (_session == null || !_session.Enabled || _session.Ended)
            {
                return;
            }

            PollBrowserSegment();
            if (_session.SaveIfDue(Now))
            {
                ArmBrowser();
            }

            ReportBrowserLive();
        }
    }
}
