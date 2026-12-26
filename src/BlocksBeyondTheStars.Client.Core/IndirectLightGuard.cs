// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>What to do with Unity's traced light before a camera draws (<see cref="IndirectLightGuard.Step"/>).</summary>
    public enum IndirectLightStep
    {
        /// <summary>Nothing: the light runs, or it is released already.</summary>
        Keep,

        /// <summary>Release its resources: the gameplay camera has not used them for a while.</summary>
        Release,

        /// <summary>Drop whatever is there and let Unity build it anew in this frame.</summary>
        Renew,
    }

    /// <summary>
    /// Decides when Unity's traced light (Surface Cache GI) is released, built anew or given up (#4361, #4671).
    /// <para>In a player Unity's scene tracking switches itself off when nobody asks it for changes for more than 64
    /// frames, and the next frame that uses the light then throws <see cref="IsLostTracking">one certain exception</see> —
    /// every frame, so nothing is drawn any more. So the light is released after <see cref="IdleFrames"/> frames that did
    /// not use it, and built anew by the first one that does.</para>
    /// <para>The second line, for whatever gets past that: when the exception is logged all the same, the next frame
    /// builds the light anew, and after <see cref="FailureLimit"/> failures within <see cref="FailureWindowSeconds"/> the
    /// session goes on with the classic light. Main thread only; the caller owns the clock and Unity's objects.</para>
    /// </summary>
    public sealed class IndirectLightGuard
    {
        /// <summary>Frames without the light after which it is released: half of Unity's own limit.</summary>
        public const int IdleFrames = 32;

        /// <summary>This many failures within <see cref="FailureWindowSeconds"/> end the traced light for the session.</summary>
        public const int FailureLimit = 3;

        /// <summary>The time the failures are counted in.</summary>
        public const double FailureWindowSeconds = 60;

        private readonly Queue<double> _recentFailures = new();
        private int _lastUsedFrame = -1;
        private int _builtFrame = -1;
        private int _failedFrame = -1;
        private bool _released;
        private bool _broken;
        private int _lastGap;
        private int _longestGap;
        private int _blindFrames;
        private double _sessionBegan = -1;

        /// <summary>The light failed too often: the classic light until the next session.</summary>
        public bool GivenUp { get; private set; }

        /// <summary>How often the light was built since the game started.</summary>
        public int Renewals { get; private set; }

        /// <summary>How often it failed in this session.</summary>
        public int Failures { get; private set; }

        /// <summary>Whether a logged exception is the one Unity throws once it lost track of the scene: a null list of
        /// changed renderers. Cheap for every other log entry.</summary>
        public static bool IsLostTracking(string? condition, string? stackTrace)
            => condition != null && stackTrace != null
               && condition.StartsWith("NullReferenceException", StringComparison.Ordinal)
               && stackTrace.IndexOf("SurfaceCacheWorldAdapter.UpdateMeshRenderers", StringComparison.Ordinal) >= 0;

        /// <summary>A world was entered: the failures of the last session do not count any more, the light gets a new
        /// chance. Returns true when it had been given up, so the caller switches it on again.</summary>
        public bool BeginSession(double now)
        {
            bool wasGivenUp = GivenUp;
            GivenUp = false;
            Failures = 0;
            _recentFailures.Clear();
            _sessionBegan = now;
            return wasGivenUp;
        }

        /// <summary>The world was left.</summary>
        public void EndSession() => _sessionBegan = -1;

        /// <summary>Before a camera draws. <paramref name="wanted"/>: it is the gameplay camera and the light is on.
        /// <paramref name="draws"/>: it stands on the lit renderer, shows something and has something to draw into — a
        /// frame that begins and draws nothing does not use the light either, however often it comes (a cutscene's stage
        /// blinds the gameplay camera for its whole length).</summary>
        public IndirectLightStep Step(int frame, bool wanted, bool draws)
        {
            if (wanted && !draws)
            {
                _blindFrames++;
            }

            int idle = _lastUsedFrame < 0 ? int.MaxValue : frame - _lastUsedFrame;
            if (!wanted || !draws || GivenUp)
            {
                if (_released || (idle <= IdleFrames && !(GivenUp && _broken)))
                {
                    return IndirectLightStep.Keep;
                }

                _released = true;
                return IndirectLightStep.Release;
            }

            _lastUsedFrame = frame;
            _lastGap = idle;
            if (!_released && !_broken && idle <= IdleFrames)
            {
                _longestGap = Math.Max(_longestGap, idle);
                return IndirectLightStep.Keep;
            }

            _released = false;
            _broken = false;
            _builtFrame = frame;
            _longestGap = 0;
            _blindFrames = 0;
            Renewals++;
            return IndirectLightStep.Renew;
        }

        /// <summary>The exception was logged. Returns what the guard knew at that moment, for the crash report; null when
        /// this frame's failure is counted already.</summary>
        public IndirectLightReportInfo? Fail(int frame, double now)
        {
            if (frame == _failedFrame)
            {
                return null;
            }

            _failedFrame = frame;
            _broken = true;
            Failures++;
            while (_recentFailures.Count > 0 && now - _recentFailures.Peek() > FailureWindowSeconds)
            {
                _recentFailures.Dequeue();
            }

            _recentFailures.Enqueue(now);
            GivenUp |= _recentFailures.Count >= FailureLimit;
            return new IndirectLightReportInfo
            {
                IdleFrames = _lastGap == int.MaxValue ? -1 : _lastGap,
                LongestIdleFrames = _longestGap,
                BlindFrames = _blindFrames,
                FramesSinceBuilt = _builtFrame < 0 ? -1 : frame - _builtFrame,
                Renewals = Renewals,
                SecondsInSession = _sessionBegan < 0 ? -1 : (int)Math.Max(0, now - _sessionBegan),
                Failures = Failures,
                GivenUp = GivenUp,
            };
        }
    }
}
