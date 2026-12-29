// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// #4760: a world's play time as the HUD shows it, the total and this session's part of it.
    /// The server counts it (only while somebody is joined and the world is not held for the pause menu) and the client
    /// counts along between two messages by the same rule, so the shown total is the one the save keeps and goes on where
    /// it stood after a restart. The session line above it follows
    /// the same rule, so it never shows more than the total.
    /// <para>Pure: every call gets the time (real seconds that never run backwards).</para>
    /// </summary>
    public sealed class PlaytimeClock
    {
        /// <summary>How far the client's count may be off before the server's replaces it. The server sends whole seconds
        /// and the message needs a moment, so less than this is no difference and would only make the seconds jump.</summary>
        public const double Tolerance = 2.0;

        private double _total;
        private double _session;
        private double _since;
        private bool _started;
        private bool _held;

        /// <summary>The world was joined (again): <paramref name="serverTotal"/> is what the save has counted so far. The
        /// session goes on over a rejoin, without the time the world did not count in between.</summary>
        public void Start(long serverTotal, double now)
        {
            double total = Math.Max(0L, serverTotal);
            _session = Math.Max(0.0, Session(now) + Math.Min(0.0, total - Total(now)));
            _total = total;
            _since = now;
            _started = true;
            _held = false;
        }

        /// <summary>The server holds the world (the pause menu, alone or as a group) or lets it run on.</summary>
        public void SetHeld(bool held, double now)
        {
            (_total, _session) = (Total(now), Session(now));
            _since = now;
            _held = held;
        }

        /// <summary>The server's count, sent along with the environment every few seconds: it wins when the client drifted
        /// (a browser tab in the background, a server that ran slowly). An older server does not send it (0).</summary>
        public void Correct(long serverTotal, double now)
        {
            if (!_started || serverTotal <= 0 || Math.Abs(serverTotal - Total(now)) < Tolerance)
            {
                return;
            }

            _session = Math.Max(0.0, Session(now) + (serverTotal - Total(now)));
            _total = serverTotal;
            _since = now;
        }

        /// <summary>The total in seconds at <paramref name="now"/>; 0 before the first join.</summary>
        public double Total(double now) => _total + Running(now);

        /// <summary>This session's part of the total in seconds at <paramref name="now"/>; 0 before the first join.</summary>
        public double Session(double now) => _session + Running(now);

        private double Running(double now) => !_started || _held ? 0.0 : Math.Max(0.0, now - _since);
    }
}
