// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The item frames (#4338) whose icon could not be resolved yet — the icon atlas or a generated picture was not ready
    /// when the frame was built. The view asks <see cref="Due"/> once a frame. It answers true only now and then: first
    /// after <see cref="FirstDelay"/> seconds, then at doubling intervals up to <see cref="MaxDelay"/>. On such a moment the
    /// view tries the waiting icons once more and rebuilds each frame whose icon is there now. A frame that is noted
    /// again starts the short interval anew. Unity-free, so the timing is tested headless.
    /// </summary>
    public sealed class IconRetryQueue
    {
        /// <summary>Seconds until the first retry after a frame is noted.</summary>
        public const float FirstDelay = 0.5f;

        /// <summary>The longest wait between two retries.</summary>
        public const float MaxDelay = 8f;

        private readonly HashSet<(string Frame, int Id)> _waiting = new HashSet<(string Frame, int Id)>();
        private float _delay = FirstDelay;
        private float _dueAt = float.PositiveInfinity;

        /// <summary>How many frames wait for their icon.</summary>
        public int Count => _waiting.Count;

        /// <summary>The frames that wait, as (poster frame, entry id).</summary>
        public IReadOnlyCollection<(string Frame, int Id)> Waiting => _waiting;

        /// <summary>A frame was built without its icon at <paramref name="now"/>: it is tried again soon.</summary>
        public void Note(string frame, int id, float now)
        {
            if (!_waiting.Add((frame ?? string.Empty, id)))
            {
                return;
            }

            _delay = FirstDelay;
            _dueAt = Math.Min(_dueAt, now + FirstDelay);
        }

        /// <summary>The frame has its icon now, or is gone.</summary>
        public void Forget(string frame, int id)
        {
            _waiting.Remove((frame ?? string.Empty, id));
            if (_waiting.Count == 0)
            {
                _dueAt = float.PositiveInfinity;
                _delay = FirstDelay;
            }
        }

        /// <summary>True when the waiting icons should be tried now — never with nothing waiting. Each true answer sets the
        /// next moment at the doubled interval (at most <see cref="MaxDelay"/>).</summary>
        public bool Due(float now)
        {
            if (_waiting.Count == 0 || now < _dueAt)
            {
                return false;
            }

            _delay = Math.Min(_delay * 2f, MaxDelay);
            _dueAt = now + _delay;
            return true;
        }

        /// <summary>Forgets every waiting frame (the world was left).</summary>
        public void Clear()
        {
            _waiting.Clear();
            _dueAt = float.PositiveInfinity;
            _delay = FirstDelay;
        }
    }
}
