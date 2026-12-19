// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The two local play-time records.</summary>
    public enum PlaytimeSlot
    {
        /// <summary>The running session (<c>session.json</c> / <c>bbs.playtime.session</c>).</summary>
        Session,

        /// <summary>An earlier session waiting to be sent (<c>pending.json</c> / <c>bbs.playtime.pending</c>).</summary>
        Pending,
    }

    /// <summary>Where the records live: files on the desktop (<see cref="PlaytimeFileStore"/>), <c>localStorage</c> in the
    /// browser. Every member is best effort and never throws — a failed write only costs one session length.</summary>
    public interface IPlaytimeStore
    {
        /// <summary>The stored text, or null when there is none (or it cannot be read).</summary>
        string? Read(PlaytimeSlot slot);

        /// <summary>Stores <paramref name="text"/>; false on failure.</summary>
        bool Write(PlaytimeSlot slot, string text);

        /// <summary>Removes the record (nothing happens when there is none).</summary>
        void Delete(PlaytimeSlot slot);
    }

    /// <summary>
    /// One program run's play-time bookkeeping over an <see cref="IPlaytimeStore"/>, with the clock injected and the
    /// program's own run time (<c>Time.realtimeSinceStartup</c> in Unity) passed in: the start decision
    /// (<see cref="Begin"/>), the periodic saves (<see cref="SaveIfDue"/>), the end of the session (<see cref="End"/> for a
    /// quit that reports, <see cref="MarkUpdateQuit"/> for the update restart), and the switch (<see cref="SetEnabled"/>).
    /// Switched off, no record holds any play time; the update-quit marker (seconds 0) is still written so the restart
    /// is counted as such.
    /// </summary>
    public sealed class PlaytimeSession
    {
        private readonly IPlaytimeStore _store;
        private readonly Func<DateTime> _utcNow;
        private int _carried;
        private double _origin;
        private double _nextSaveAt;

        public PlaytimeSession(IPlaytimeStore store, Func<DateTime> utcNow)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _utcNow = utcNow ?? throw new ArgumentNullException(nameof(utcNow));
        }

        /// <summary>Whether play time is kept and reported (the player's setting).</summary>
        public bool Enabled { get; private set; }

        /// <summary>True once <see cref="Begin"/> ran.</summary>
        public bool Begun { get; private set; }

        /// <summary>True once the session ended (<see cref="End"/> or <see cref="MarkUpdateQuit"/>): no more saves.</summary>
        public bool Ended { get; private set; }

        /// <summary>The start decision of <see cref="Begin"/> (<see cref="PlaytimeStartDecision.None"/> before it).</summary>
        public PlaytimeStartDecision Start { get; private set; } = PlaytimeStartDecision.None;

        /// <summary>
        /// Program start: a leftover session record becomes the pending one (replacing an older pending — only the youngest
        /// is kept), then <see cref="PlaytimeRules.Decide"/> picks update restart / late report / nothing. The pending record
        /// stays only while its seconds wait for the feed's answer (<see cref="ConfirmLateDelivered"/>); switched off, every
        /// record goes. Once per run.
        /// </summary>
        public PlaytimeStartDecision Begin(bool enabled, double realtime)
        {
            if (Begun)
            {
                return Start;
            }

            Begun = true;
            Enabled = enabled;
            var leftover = PlaytimeRules.Parse(_store.Read(PlaytimeSlot.Session));
            PlaytimeRecord? pending;
            if (leftover != null)
            {
                _store.Write(PlaytimeSlot.Pending, PlaytimeRules.Serialize(leftover));
                pending = leftover;
            }
            else
            {
                pending = PlaytimeRules.Parse(_store.Read(PlaytimeSlot.Pending));
            }

            _store.Delete(PlaytimeSlot.Session); // moved, broken or absent — this run writes its own
            Start = PlaytimeRules.Decide(pending, _utcNow(), enabled);
            if (Start.LateSeconds < 1)
            {
                _store.Delete(PlaytimeSlot.Pending);
            }

            _carried = Start.CarriedSeconds;
            _origin = 0;
            if (Enabled)
            {
                Save(realtime);
            }

            return Start;
        }

        /// <summary>The session length at <paramref name="realtime"/>: the carried seconds plus this segment's run time, capped.</summary>
        public int Seconds(double realtime) => PlaytimeRules.Clamp(_carried + Math.Max(0, realtime - _origin));

        /// <summary>Saves the running session when the cadence (<see cref="PlaytimeRules.SaveInterval"/>) says so; true
        /// when it wrote. Cheap to call every frame.</summary>
        public bool SaveIfDue(double realtime)
        {
            if (!Begun || !Enabled || Ended || realtime < _nextSaveAt)
            {
                return false;
            }

            Save(realtime);
            return true;
        }

        /// <summary>Writes the running session's record now and schedules the next save.</summary>
        public void Save(double realtime)
        {
            if (!Begun || !Enabled || Ended)
            {
                return;
            }

            _store.Write(PlaytimeSlot.Session, PlaytimeRules.Serialize(new PlaytimeRecord(Seconds(realtime), _utcNow(), false)));
            _nextSaveAt = realtime + PlaytimeRules.SaveInterval(realtime);
        }

        /// <summary>A new segment from 0: the browser page came back from the back/forward cache, or showed again after
        /// more than <see cref="PlaytimeRules.BrowserLongHideSeconds"/> hidden (#4476). Its earlier part was reported when
        /// the page went away or was hidden, or waits as the pending record.</summary>
        public void RestartSegment(double realtime)
        {
            _carried = 0;
            _origin = realtime;
            Ended = false;
            Save(realtime);
        }

        /// <summary>The inbox answered the feed request that carried <c>ls</c>: the pending record is delivered.</summary>
        public void ConfirmLateDelivered()
        {
            if (Begun && Start.LateSeconds >= 1)
            {
                _store.Delete(PlaytimeSlot.Pending);
            }
        }

        /// <summary>
        /// The player's switch, at once: off deletes both records and stops saving; on starts saving again from now on
        /// (the run time so far still counts — it is how long the program has been open).
        /// </summary>
        public void SetEnabled(bool enabled, double realtime)
        {
            if (!Begun || enabled == Enabled)
            {
                return;
            }

            Enabled = enabled;
            if (!enabled)
            {
                _store.Delete(PlaytimeSlot.Session);
                _store.Delete(PlaytimeSlot.Pending);
                return;
            }

            Save(realtime);
        }

        /// <summary>The quit that reports: writes the final record (kept until <see cref="ReportAnswered"/> says the report
        /// is done) and returns the seconds to report; 0 when nothing is to be reported (switched off, not begun, already
        /// ended).</summary>
        public int End(double realtime)
        {
            if (!Begun || !Enabled || Ended)
            {
                return 0;
            }

            int seconds = Seconds(realtime);
            _store.Write(PlaytimeSlot.Session, PlaytimeRules.Serialize(new PlaytimeRecord(seconds, _utcNow(), false)));
            Ended = true;
            return seconds;
        }

        /// <summary>The report's outcome: <paramref name="responseCode"/> 2xx/4xx deletes the final record, anything else
        /// (network error, timeout, 5xx) keeps it for the late report of the next start.</summary>
        public void ReportAnswered(long responseCode)
        {
            if (Ended && PlaytimeRules.ReportDone(responseCode))
            {
                _store.Delete(PlaytimeSlot.Session);
            }
        }

        /// <summary>The quit for an in-app update restart: the record with <c>updateQuit</c> and the final seconds (0 while
        /// switched off — then it carries only the marker), no report. The restarted program continues from it.</summary>
        public void MarkUpdateQuit(double realtime)
        {
            if (!Begun)
            {
                return;
            }

            int seconds = Enabled ? Seconds(realtime) : 0;
            _store.Write(PlaytimeSlot.Session, PlaytimeRules.Serialize(new PlaytimeRecord(seconds, _utcNow(), true)));
            Ended = true;
        }
    }
}
