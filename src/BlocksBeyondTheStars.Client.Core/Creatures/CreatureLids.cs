// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The eyelids of one animal: how far they are down right now. They used to be open or shut, with a blink between; a lid
    /// that rests part of the way down is what makes a face look sleepy or content, and one that is suddenly all the way up
    /// makes it look startled. The lid hangs from the top edge of the eye (<see cref="Offset"/>), so a half-shut eye is covered
    /// from above and never has a bar across its middle.
    /// </summary>
    public sealed class CreatureLids
    {
        /// <summary>Content: being greeted. A hint of a smile; further down the same lid reads as bored.</summary>
        public const float Content = 0.12f;

        /// <summary>Below this the lid is not drawn at all.</summary>
        public const float Hidden = 0.03f;

        private const float BlinkSeconds = 0.13f;

        private float _rest;
        private float _blink = 1f;
        private float _next;
        private bool _twice;
        private int _blinks;

        /// <summary>The animal's own number.</summary>
        public int Seed { get; set; }

        /// <summary>0 open … 1 shut.</summary>
        public float Closed { get; private set; }

        /// <summary>True when there is something of the lid to see.</summary>
        public bool Visible => Closed > Hidden;

        public CreatureLids(int seed)
        {
            Seed = seed;
            _next = 1f + (4f * CreatureIdleActs.Roll(seed, 0, 31));
        }

        /// <summary>One step of time.</summary>
        /// <param name="dt">Seconds since the last step.</param>
        /// <param name="mood">Where the lid rests: 0 wide open, <see cref="Content"/>, 1 asleep.</param>
        /// <param name="startled">Eyes wide: no blinking and nothing half shut.</param>
        public void Step(float dt, float mood, bool startled)
        {
            if (dt <= 0f)
            {
                return;
            }

            float want = startled ? 0f : mood < 0f ? 0f : mood > 1f ? 1f : mood;
            _rest += (want - _rest) * (1f - (float)Math.Exp(-(startled ? 22f : 7f) * dt));
            if (_blink < 1f)
            {
                _blink = Math.Min(1f, _blink + (dt / BlinkSeconds));
                if (_blink >= 1f && _twice)
                {
                    _twice = false;
                    _blink = 0f;
                }
            }
            else if (!startled && (_next -= dt) <= 0f)
            {
                _blinks++;
                _blink = 0f;
                _twice = CreatureIdleActs.Roll(Seed, _blinks, 32) < 0.2f;
                _next = 2.5f + (3.5f * CreatureIdleActs.Roll(Seed, _blinks, 33));
            }

            float shut = _blink < 1f && !startled ? (float)Math.Sin(_blink * Math.PI) : 0f;
            float closed = Math.Max(_rest, shut);
            Closed = closed > 0.985f ? 1f : closed < Hidden ? 0f : closed;
        }

        /// <summary>How far a lid that is squeezed to <paramref name="closed"/> of its height has to be moved up, so that its
        /// upper edge (<paramref name="top"/> above the eye's middle) stays where it is.</summary>
        public static float Offset(float closed, float top) => top * (1f - closed);
    }
}
