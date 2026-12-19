// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Globalization;
using System.Text.Json;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// One locally kept session length: <c>{"seconds": &lt;int&gt;, "savedAt": "&lt;ISO-8601 UTC&gt;", "updateQuit":
    /// &lt;bool&gt;}</c>. The running session keeps one (<c>session</c>), an earlier session whose report never arrived
    /// another (<c>pending</c>). Nothing about the player — only how long the program was open.
    /// </summary>
    public sealed class PlaytimeRecord
    {
        public PlaytimeRecord(int seconds, DateTime? savedAtUtc, bool updateQuit)
        {
            Seconds = PlaytimeRules.Clamp(seconds);
            SavedAtUtc = savedAtUtc?.ToUniversalTime();
            UpdateQuit = updateQuit;
        }

        /// <summary>The session length so far, 0 … <see cref="PlaytimeRules.MaxSeconds"/>.</summary>
        public int Seconds { get; }

        /// <summary>When the record was written (UTC); null when the stored value was missing or unreadable.</summary>
        public DateTime? SavedAtUtc { get; }

        /// <summary>True when the program quit for an in-app update restart.</summary>
        public bool UpdateQuit { get; }
    }

    /// <summary>What a program start does with the record an earlier session left behind (<see cref="PlaytimeRules.Decide"/>).</summary>
    public sealed class PlaytimeStartDecision
    {
        /// <summary>Nothing left behind, nothing to send.</summary>
        public static readonly PlaytimeStartDecision None = new PlaytimeStartDecision(false, 0, 0);

        public PlaytimeStartDecision(bool updateRestart, int carriedSeconds, int lateSeconds)
        {
            UpdateRestart = updateRestart;
            CarriedSeconds = carriedSeconds;
            LateSeconds = lateSeconds;
        }

        /// <summary>This start is the restart of an in-app update: the feed request carries <c>k=update</c>.</summary>
        public bool UpdateRestart { get; }

        /// <summary>Seconds the new session continues from (the update restart's earlier part).</summary>
        public int CarriedSeconds { get; }

        /// <summary>An earlier session's length to send late with the feed request as <c>ls</c>; 0 = none. While it is
        /// set the pending record is kept until the inbox has answered.</summary>
        public int LateSeconds { get; }
    }

    /// <summary>
    /// The Unity-free rules of the anonymous play-time report (the program's open time from start to quit, capped at 24 h):
    /// the record format, the start decision, the save cadence, the report address and when a report counts as done.
    /// The Unity wiring is <c>Playtime</c> (client scripts); the inbox side is <c>/api/playtime</c> and the feed's
    /// <c>ls</c>/<c>k</c> parameters in the report host.
    /// </summary>
    public static class PlaytimeRules
    {
        /// <summary>The cap of one session: 24 hours.</summary>
        public const int MaxSeconds = 86400;

        /// <summary>How young an update-quit record must be for the next start to count as its update restart.</summary>
        public static readonly TimeSpan UpdateRestartWindow = TimeSpan.FromMinutes(10);

        /// <summary>How far in the future an update-quit record may claim to be written (a clock nudged backwards a
        /// little) and still count; anything further is a clock jump and is no update restart.</summary>
        public static readonly TimeSpan ClockTolerance = TimeSpan.FromMinutes(1);

        /// <summary>The save interval while the program has been open for less than <see cref="FastPhaseSeconds"/>.</summary>
        public const double FastSaveSeconds = 15;

        /// <summary>The save interval after that.</summary>
        public const double SlowSaveSeconds = 60;

        /// <summary>The first five minutes are saved more often — short sessions are the ones the stats filter on.</summary>
        public const double FastPhaseSeconds = 300;

        /// <summary>The desktop quit waits at most this long for the report's answer.</summary>
        public const double QuitBudgetSeconds = 1.5;

        /// <summary>The browser's first interim report, after this many seconds of the session (#4474).</summary>
        public const int FirstLiveReportSeconds = 15;

        /// <summary>The browser's interim reports come every this many seconds while the session is younger than
        /// <see cref="FastPhaseSeconds"/> ...</summary>
        public const int FastLiveReportSeconds = 60;

        /// <summary>... and every this many seconds after that.</summary>
        public const int SlowLiveReportSeconds = 300;

        /// <summary>Unity asks for an interim report this many seconds after its step (<see cref="LiveReportDue"/>).</summary>
        public const int LiveReportSlackSeconds = 1;

        /// <summary>A browser page hidden for longer than this ends its session at the moment it was hidden; shown again,
        /// it starts a new one (#4476). The page script (<c>BbsPlaytime.jslib</c>) holds the same value.</summary>
        public const int BrowserLongHideSeconds = 1800;

        /// <summary>The browser's <c>localStorage</c> key of the running session.</summary>
        public const string BrowserSessionKey = "bbs.playtime.session";

        /// <summary>The browser's <c>localStorage</c> key of an earlier session waiting to be sent.</summary>
        public const string BrowserPendingKey = "bbs.playtime.pending";

        private const string ReportRoute = "/api/playtime";

        /// <summary>Whole seconds, 0 … <see cref="MaxSeconds"/> (negative, NaN → 0).</summary>
        public static int Clamp(double seconds)
        {
            if (double.IsNaN(seconds) || seconds <= 0)
            {
                return 0;
            }

            return seconds >= MaxSeconds ? MaxSeconds : (int)Math.Floor(seconds);
        }

        /// <summary>The record as stored: <c>{"seconds":…,"savedAt":"…","updateQuit":…}</c>.</summary>
        public static string Serialize(PlaytimeRecord record)
        {
            if (record == null)
            {
                throw new ArgumentNullException(nameof(record));
            }

            string savedAt = (record.SavedAtUtc ?? DateTime.UtcNow).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
            return "{\"seconds\":" + record.Seconds.ToString(CultureInfo.InvariantCulture)
                   + ",\"savedAt\":\"" + savedAt + "\",\"updateQuit\":" + (record.UpdateQuit ? "true" : "false") + "}";
        }

        /// <summary>A stored record, tolerantly: anything that is not an object with a non-negative number
        /// <c>seconds</c> is no record (null). A missing or unreadable <c>savedAt</c> stays null (the record then never
        /// marks an update restart), a missing <c>updateQuit</c> is false.</summary>
        public static PlaytimeRecord? Parse(string? json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return null;
            }

            try
            {
                using var doc = JsonDocument.Parse(json!);
                var root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("seconds", out var s)
                    || s.ValueKind != JsonValueKind.Number || !s.TryGetDouble(out double seconds) || seconds < 0)
                {
                    return null;
                }

                DateTime? savedAt = null;
                if (root.TryGetProperty("savedAt", out var at) && at.ValueKind == JsonValueKind.String
                    && DateTime.TryParse(at.GetString(), CultureInfo.InvariantCulture,
                        DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var parsed))
                {
                    savedAt = DateTime.SpecifyKind(parsed, DateTimeKind.Utc);
                }

                bool updateQuit = root.TryGetProperty("updateQuit", out var u) && u.ValueKind == JsonValueKind.True;
                return new PlaytimeRecord(Clamp(seconds), savedAt, updateQuit);
            }
            catch (JsonException)
            {
                return null;
            }
        }

        /// <summary>
        /// The start decision for the record an earlier session left (<paramref name="pending"/>, the youngest one):
        /// an update-quit record at most <see cref="UpdateRestartWindow"/> old makes this start an update restart, which
        /// continues from its seconds (only while <paramref name="sendPlaytime"/> — the marker itself is sent either way);
        /// otherwise a record of at least one second is sent late as <c>ls</c> (only while <paramref name="sendPlaytime"/>).
        /// </summary>
        public static PlaytimeStartDecision Decide(PlaytimeRecord? pending, DateTime nowUtc, bool sendPlaytime)
        {
            if (pending == null)
            {
                return PlaytimeStartDecision.None;
            }

            if (IsUpdateRestart(pending, nowUtc))
            {
                return new PlaytimeStartDecision(true, sendPlaytime ? pending.Seconds : 0, 0);
            }

            return sendPlaytime && pending.Seconds >= 1
                ? new PlaytimeStartDecision(false, 0, pending.Seconds)
                : PlaytimeStartDecision.None;
        }

        /// <summary>Whether <paramref name="record"/> is an update quit written at most <see cref="UpdateRestartWindow"/>
        /// before <paramref name="nowUtc"/> (and not more than <see cref="ClockTolerance"/> after it).</summary>
        public static bool IsUpdateRestart(PlaytimeRecord record, DateTime nowUtc)
        {
            if (record == null || !record.UpdateQuit || record.SavedAtUtc == null)
            {
                return false;
            }

            TimeSpan age = nowUtc.ToUniversalTime() - record.SavedAtUtc.Value;
            return age <= UpdateRestartWindow && age >= -ClockTolerance;
        }

        /// <summary>The interval until the next save of the running session, after <paramref name="elapsedSeconds"/>
        /// seconds of this program run: <see cref="FastSaveSeconds"/> during the first <see cref="FastPhaseSeconds"/>,
        /// then <see cref="SlowSaveSeconds"/>.</summary>
        public static double SaveInterval(double elapsedSeconds)
            => elapsedSeconds < FastPhaseSeconds ? FastSaveSeconds : SlowSaveSeconds;

        /// <summary>
        /// When the browser sends its next interim report while the page is visible, after one at (or a session of)
        /// <paramref name="seconds"/>: at <see cref="FirstLiveReportSeconds"/>, then on every full
        /// <see cref="FastLiveReportSeconds"/> up to <see cref="FastPhaseSeconds"/>, then on every full
        /// <see cref="SlowLiveReportSeconds"/> — so a crashed, hung or shut-down page loses at most one interval, and the
        /// short sessions the statistics filter on are reported often (#4474). Each report after the first corrects the
        /// same session in the inbox (<c>r=</c>), so the count of sessions does not grow with it.
        /// </summary>
        public static int NextLiveReport(int seconds)
        {
            if (seconds < FirstLiveReportSeconds)
            {
                return FirstLiveReportSeconds;
            }

            int step = seconds < FastPhaseSeconds ? FastLiveReportSeconds : SlowLiveReportSeconds;
            return (seconds / step + 1) * step;
        }

        /// <summary>
        /// Whether Unity asks the page for the interim report <paramref name="next"/> (from <see cref="NextLiveReport"/>)
        /// at a session of <paramref name="seconds"/>: <see cref="LiveReportSlackSeconds"/> after the step. The page counts
        /// on its own clock, armed with the session's whole seconds, so it runs up to a second behind; asked on the step
        /// itself it sent one second short of the inbox's bucket edge (a WebGL build sent 14, 59, 119 instead of
        /// 15, 60, 120), and a session that ended there was booked one bucket too short.
        /// </summary>
        public static bool LiveReportDue(int seconds, int next) => seconds >= next + LiveReportSlackSeconds;

        /// <summary>The report address <c>{inbox}/api/playtime?v=&lt;version&gt;&amp;p=&lt;platform&gt;</c> without the
        /// seconds — the browser appends <c>&amp;s=&lt;seconds&gt;</c> itself when the page goes away. Empty without a
        /// version or a platform word (no report then).</summary>
        public static string ReportBaseUrl(string? inboxBase, string? version, string? platform)
        {
            if (string.IsNullOrEmpty(version) || string.IsNullOrEmpty(platform))
            {
                return string.Empty;
            }

            return WhatsNewSource.NormalizeBase(inboxBase) + ReportRoute + WhatsNewSource.CountingQuery(version!, platform!);
        }

        /// <summary>The full report address with <c>&amp;s=&lt;seconds&gt;</c> (capped); empty when
        /// <see cref="ReportBaseUrl"/> is.</summary>
        public static string ReportUrl(string? inboxBase, string? version, string? platform, int seconds)
        {
            string url = ReportBaseUrl(inboxBase, version, platform);
            return url.Length == 0 ? url : url + "&s=" + Clamp(seconds).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Whether a report answered with <paramref name="responseCode"/> is done (the local record goes): any 2xx
        /// or 4xx. A network error or timeout (code 0), a 3xx or a 5xx keeps the record — it is sent late next time.</summary>
        public static bool ReportDone(long responseCode)
            => (responseCode >= 200 && responseCode < 300) || (responseCode >= 400 && responseCode < 500);

        /// <summary>Whether a feed answer confirms the late <c>ls</c> report: only the inbox's 200 or 304.</summary>
        public static bool FeedConfirmsLate(long responseCode) => responseCode == 200 || responseCode == 304;
    }
}
