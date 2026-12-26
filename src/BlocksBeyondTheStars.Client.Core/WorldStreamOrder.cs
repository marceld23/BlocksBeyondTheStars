// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Orders the world stream (chunks, block changes) against the JoinAccepted / WorldReset that introduces its world
    /// (#1534, #4670). The two travel on two channels: each keeps its own order, nothing orders one against the other.
    /// <para>A stream message carries the number of its world, and that number belongs to the PLACE, not to the visit. So on
    /// a journey A → B → A a piece of A that arrives while the client stands in B can be two things: a leftover of the first
    /// visit, still draining, or the first ground of the second one, which overtook its announcement. The server counts the
    /// latter as sent and does not send it again — thrown away, it is a hole in the ground right at the landing pad. Both
    /// kinds are therefore parked, and the stream's own order tells them apart:</para>
    /// <list type="bullet">
    /// <item>The first stream message of the current world proves that everything parked before it is a leftover: dropped.</item>
    /// <item>What is parked after that belongs to a world still to come, and waits for its announcement.</item>
    /// <item>Another world is announced: what was parked ahead of that world's own pieces is dropped.</item>
    /// </list>
    /// <para>One place can be announced twice in a row (a pilot who dies in flight above A recovers on A). Its early pieces
    /// looked current and went straight through, into the world the announcement then clears — so the last few seconds of the
    /// current world's stream are remembered and handed on again.</para>
    /// <para>Pieces come out in the order the server sent them, before anything that arrives later — so an old piece of
    /// ground can never replace a newer one. Transports with a single channel (loopback, WebSocket) park nothing.</para>
    /// </summary>
    public sealed class WorldStreamOrder
    {
        /// <summary>The most messages parked at a time; beyond it the oldest goes first.</summary>
        public const int MaxParked = 512;

        /// <summary>A piece parked longer than this is a leftover, whatever is announced: an announcement is overtaken by
        /// round trips, not by half a minute. Matters only for a world left again without one stream message of its own.</summary>
        public const double LeftoverSeconds = 30;

        /// <summary>The most one step of the clock counts: a frozen game (a hitch, an alt-tabbed window) ages nothing,
        /// because the announcement may lie in the same backlog as the piece that overtook it.</summary>
        public const double LongestStepSeconds = 0.25;

        /// <summary>How far back the current world's stream is remembered, for an announcement of the same world again.</summary>
        public const double RecentSeconds = 3;

        private static readonly object[] Nothing = Array.Empty<object>();

        private readonly LinkedList<Piece> _parked = new();
        private readonly LinkedList<Piece> _recent = new(); // the current world's, let through already
        private double _clock;
        private bool _currentSeen; // a stream message of the current world was let through since its announcement

        /// <summary>The world announced last (0 = none yet, or a server that does not number its worlds).</summary>
        public int CurrentWorldId { get; private set; }

        /// <summary>How many messages wait for the announcement of their world.</summary>
        public int ParkedCount => _parked.Count;

        /// <summary>Forgets everything: the connection is gone.</summary>
        public void Reset()
        {
            CurrentWorldId = 0;
            _currentSeen = false;
            _parked.Clear();
            _recent.Clear();
        }

        /// <summary>Moves the clock the pieces age by (seconds since the last call).</summary>
        public void Advance(double seconds)
        {
            _clock += Math.Max(0, Math.Min(LongestStepSeconds, seconds));
            while (_recent.First is { } oldest && _clock - oldest.Value.At > RecentSeconds)
            {
                _recent.RemoveFirst();
            }
        }

        /// <summary>True when the message belongs to the current world (or carries no number) and may be used now;
        /// otherwise it is parked.</summary>
        public bool Accept(int worldId, object message)
        {
            if (worldId == 0)
            {
                return true;
            }

            if (worldId == CurrentWorldId)
            {
                if (!_currentSeen)
                {
                    _currentSeen = true;
                    _parked.Clear(); // sent before this world's first piece: leftovers of the worlds before it
                }

                var piece = new Piece(worldId, message, _clock);
                Keep(_recent, piece);
                if (_parked.Count > 0)
                {
                    Keep(_parked, piece); // sent after a world still to come: perhaps the way back from it, two journeys ahead
                }

                return true;
            }

            Keep(_parked, new Piece(worldId, message, _clock));
            return false;
        }

        private static void Keep(LinkedList<Piece> pieces, Piece piece)
        {
            if (pieces.Count >= MaxParked)
            {
                pieces.RemoveFirst();
            }

            pieces.AddLast(piece);
        }

        /// <summary>The client is told which world it stands in now. Returns the pieces of that world that came before this,
        /// in the order they were sent; the caller hands them on once the world is set up.</summary>
        public IReadOnlyList<object> Announce(int worldId)
        {
            if (worldId != CurrentWorldId || worldId == 0)
            {
                _recent.Clear();
            }

            CurrentWorldId = worldId;
            while (_parked.First is { } first
                   && (first.Value.WorldId != worldId || _clock - first.Value.At > LeftoverSeconds))
            {
                _parked.RemoveFirst();
            }

            while (_parked.First is { } next && next.Value.WorldId == worldId)
            {
                _parked.RemoveFirst();
                Keep(_recent, next.Value);
            }

            // What is still parked was sent after these: a later world's, waiting for its own announcement.
            _currentSeen = _recent.Count > 0;
            if (!_currentSeen)
            {
                return Nothing;
            }

            var early = new List<object>(_recent.Count);
            foreach (var piece in _recent)
            {
                early.Add(piece.Message);
            }

            return early;
        }

        private readonly struct Piece
        {
            public Piece(int worldId, object message, double at)
            {
                WorldId = worldId;
                Message = message;
                At = at;
            }

            public int WorldId { get; }

            public object Message { get; }

            /// <summary>The clock when it arrived.</summary>
            public double At { get; }
        }
    }
}
