// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>Where the player is, seen from the animal's head, and what the animal is like.</summary>
    public struct CreatureGazeInput
    {
        /// <summary>The player is close enough (and visible to it) to be looked at.</summary>
        public bool Seen;

        /// <summary>This animal is one of the few that may look now (<see cref="CreatureGazeBudget"/>).</summary>
        public bool Granted;

        /// <summary>Awake and on its feet, with nothing holding it.</summary>
        public bool Awake;

        /// <summary>Direction to the player's face against the body: + to the right (degrees).</summary>
        public float YawDeg;

        /// <summary>… and + downward (degrees).</summary>
        public float PitchDeg;

        /// <summary>Blocks to the player.</summary>
        public float Distance;

        /// <summary>0 standing … 1 at full speed.</summary>
        public float Moving;

        public bool Hostile;
        public bool Shy;
        public bool Owned;
    }

    /// <summary>
    /// What an animal makes of the player. It glances over — eyes first, the head after them, up at a face or down at a small
    /// neighbour — and looks away again. A shy one that you come up to freezes for a moment with its head up: "I have seen you".
    /// Your own animal is glad when you come back.
    /// <para>All of it is display. Whether an animal flees or follows is decided by the server; this only shows that it has
    /// noticed.</para>
    /// Unity-free, covered by plain .NET tests; the times come from the animal's own number, not from chance.
    /// </summary>
    public sealed class CreatureAttention
    {
        /// <summary>The furthest the head turns to look (degrees).</summary>
        public const float MaxYaw = 42f;

        /// <summary>The furthest it looks up.</summary>
        public const float MaxUp = 30f;

        /// <summary>The furthest it looks down.</summary>
        public const float MaxDown = 25f;

        /// <summary>The furthest the eyes turn ahead of the head, sideways.</summary>
        public const float MaxEyeYaw = 16f;

        /// <summary>… and up or down.</summary>
        public const float MaxEyePitch = 10f;

        /// <summary>How long the greeting of an owned animal lasts (seconds).</summary>
        public const float GreetSeconds = 2.4f;

        private const float BehindDeg = 120f;   // further round than this it would have to turn itself
        private const float ForgetSeconds = 4f; // out of sight this long, you count as new again
        private const float ApartSeconds = 6f;

        private float _hold;
        private float _next = 2f;
        private float _unseen; // an animal that appears right in front of you is not startled by you
        private float _apart;
        private float _notice = 1f; // at its length: none running
        private float _noticeLength = 1f;
        private float _greet = GreetSeconds;
        private int _turns;

        /// <summary>The animal's own number.</summary>
        public int Seed { get; set; }

        /// <summary>Turn of the head toward the player (degrees, + right).</summary>
        public float HeadYaw { get; private set; }

        /// <summary>Tilt of the head (degrees, + down).</summary>
        public float HeadPitch { get; private set; }

        /// <summary>Turn of the eyes on top of the head's.</summary>
        public float EyeYaw { get; private set; }

        /// <summary>Tilt of the eyes on top of the head's.</summary>
        public float EyePitch { get; private set; }

        /// <summary>True while it looks at the player.</summary>
        public bool Looking => _hold > 0f;

        /// <summary>0 … 1: frozen with the head up, because the player has just come near.</summary>
        public float Notice => Hump(_notice, _noticeLength, 0.12f, 0.35f);

        /// <summary>0 … 1: glad about its owner.</summary>
        public float Greeting => Hump(_greet, GreetSeconds, 0.2f, 0.6f);

        /// <summary>Seconds into the greeting.</summary>
        public float GreetTime => _greet;

        /// <summary>−1 … 1: the two little hops of the greeting — below zero the body dips to push off, above it is in the
        /// air.</summary>
        public float Hop => _greet is > 0.2f and < 1.2f ? (float)-Math.Sin((_greet - 0.2f) * 4.0 * Math.PI) : 0f;

        public CreatureAttention(int seed) => Seed = seed;

        /// <summary>Makes an owned animal glad right now: it was fed, or has just been tamed.</summary>
        public void Greet()
        {
            if (_greet >= GreetSeconds)
            {
                _greet = 0f;
                _apart = 0f;
            }
        }

        /// <summary>One step of time.</summary>
        public void Step(float dt, in CreatureGazeInput now)
        {
            if (dt <= 0f)
            {
                return;
            }

            StepNotice(dt, now);
            StepGreeting(dt, now);
            StepGlance(dt, now);

            // The freeze is every shy animal's own (Notice: head up, ears, eyes wide). Turning the head to you takes a place like
            // any other look, or a whole skittish herd would turn at once, and nobody looks straight behind itself.
            bool startled = _notice < _noticeLength;
            bool look = _hold > 0f || (startled && now.Granted && Math.Abs(now.YawDeg) <= BehindDeg);
            float reach = 1f - (0.5f * Clamp(now.Moving, 0f, 1f)); // walking, it only glances out of the corner of its eye
            float yaw = look ? Clamp(now.YawDeg, -MaxYaw, MaxYaw) * reach : 0f;
            float pitch = look ? Clamp(now.PitchDeg, -MaxUp, MaxDown) * reach : 0f;

            float head = 1f - (float)Math.Exp(-(startled ? 11f : 5f) * dt);
            HeadYaw += (yaw - HeadYaw) * head;
            HeadPitch += (pitch - HeadPitch) * head;

            // The eyes jump to where the head is still going, and are straight again when it has arrived.
            float eye = 1f - (float)Math.Exp(-20f * dt);
            EyeYaw += (Clamp(yaw - HeadYaw, -MaxEyeYaw, MaxEyeYaw) - EyeYaw) * eye;
            EyePitch += (Clamp(pitch - HeadPitch, -MaxEyePitch, MaxEyePitch) - EyePitch) * eye;
        }

        /// <summary>Forgets the player (a teleport, a rig that was switched off): the next meeting is no surprise.</summary>
        public void Reset()
        {
            _hold = 0f;
            _unseen = 0f;
            _apart = 0f;
            _notice = _noticeLength;
            _greet = GreetSeconds;
            HeadYaw = 0f;
            HeadPitch = 0f;
            EyeYaw = 0f;
            EyePitch = 0f;
        }

        private void StepNotice(float dt, in CreatureGazeInput now)
        {
            bool isNew = _unseen >= ForgetSeconds;
            if (_notice < _noticeLength)
            {
                _notice += dt;
            }
            else if (now.Seen && isNew && now.Awake && now.Shy && !now.Owned && !now.Hostile && now.Distance > 5f)
            {
                _noticeLength = 1.3f + (0.8f * Roll(11));
                _notice = 0f;
            }

            if (now.Seen && isNew)
            {
                _next = 0.3f + (1.2f * Roll(12)); // the first glance comes soon
            }

            _unseen = now.Seen ? 0f : _unseen + dt;
        }

        private void StepGreeting(float dt, in CreatureGazeInput now)
        {
            if (_greet < GreetSeconds)
            {
                _greet += dt;
                return;
            }

            _apart = !now.Seen || now.Distance > 9f ? _apart + dt : _apart;
            if (now.Owned && now.Awake && now.Seen && now.Distance < 5f && _apart >= ApartSeconds)
            {
                Greet();
            }
        }

        private void StepGlance(float dt, in CreatureGazeInput now)
        {
            if (!now.Seen || !now.Awake || !now.Granted || Math.Abs(now.YawDeg) > BehindDeg)
            {
                _hold = 0f;
                return;
            }

            if (now.Hostile)
            {
                _hold = 0.2f; // it keeps its eyes on you
            }
            else if (_hold > 0f)
            {
                _hold -= dt;
            }
            else if ((_next -= dt) <= 0f)
            {
                _hold = (now.Owned ? 2.5f : 1.5f) + (1.5f * Roll(13));
                _next = (now.Owned ? 2f : 4f) + (5f * Roll(14));
            }
        }

        private float Roll(int salt) => CreatureIdleActs.Roll(Seed, _turns++, salt);

        private static float Hump(float t, float length, float rise, float fall)
            => t >= length ? 0f : Math.Min(1f, Math.Min(t / rise, (length - t) / fall));

        private static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;
    }
}
