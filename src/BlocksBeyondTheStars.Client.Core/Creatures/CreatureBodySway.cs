// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The weight of a walking animal. Before this a body slid along its path like a figure on a board: it turned without
    /// leaning, stopped without dipping, and its head and tail knew nothing of either. From the velocity and the heading that
    /// are DRAWN (so it can never disagree with the picture) this works out how sharply the animal turns and how hard it
    /// speeds up or brakes, and turns that into: a lean into the curve, a nose that dips on braking and lifts on the
    /// push-off, a head that looks into the turn first, and a tail and ears that follow late.
    /// <para>Size decides how heavy it reads: a small animal leans quickly and far, a big one slowly and little. Everything is
    /// clamped to a few degrees and the body itself is not springy — only the tail and the ears swing, so nothing wobbles.</para>
    /// Unity-free so the rules are covered by plain .NET tests; the animator applies the angles. Angles follow the rig:
    /// + pitch is nose down, + yaw is to the animal's right, + roll lifts its right side.
    /// </summary>
    public sealed class CreatureBodySway
    {
        /// <summary>The furthest the head looks ahead into a turn (degrees).</summary>
        public const float MaxHeadLead = 25f;

        private const float Gravity = 18f;          // the game's jumps fall faster than on Earth; the lean fits them
        private const float SenseSeconds = 0.15f;   // the drawn velocity steps a little with every server update
        private const float MaxTurn = 240f;
        private const float MaxPush = 15f;
        private const float PushDeadZone = 0.8f;    // a walk's own small speed changes are not a start or a stop

        private float _turn;
        private float _push;
        private float _heading;
        private float _speed;
        private bool _known;
        private MotionSpring _tail;
        private MotionSpring _ears;

        /// <summary>0 = a mouse, 1 = an ox: how heavy the body moves.</summary>
        public float Weight { get; }

        /// <summary>Smoothed turn rate, degrees per second, + = to the right.</summary>
        public float TurnRate => _turn;

        /// <summary>Smoothed forward acceleration, blocks per second², + = speeding up.</summary>
        public float Push => _push;

        /// <summary>Roll of the body (degrees): it leans into the curve, so a right turn is negative.</summary>
        public float LeanDeg { get; private set; }

        /// <summary>Pitch of the body (degrees): down on braking, up on the push-off.</summary>
        public float NoseDeg { get; private set; }

        /// <summary>How far the head looks ahead into the turn (degrees).</summary>
        public float HeadLeadDeg { get; private set; }

        /// <summary>Extra yaw of the tail (degrees), swinging out of the curve and back late.</summary>
        public float TailSwingDeg { get; private set; }

        /// <summary>Extra pitch of the ears (degrees): laid back on the start, forward on the stop.</summary>
        public float EarDeg { get; private set; }

        /// <summary>A body of the given species size (1 = about a block long).</summary>
        public CreatureBodySway(float size) => Weight = WeightOf(size);

        /// <summary>How heavy a body of this size reads, 0 … 1.</summary>
        public static float WeightOf(float size) => Clamp((size - 0.5f) / 3f, 0f, 1f);

        /// <summary>Forgets the motion so far — after a teleport or when the rig was switched off for a while.</summary>
        public void Reset()
        {
            _known = false;
            _turn = 0f;
            _push = 0f;
            LeanDeg = 0f;
            NoseDeg = 0f;
            HeadLeadDeg = 0f;
            TailSwingDeg = 0f;
            EarDeg = 0f;
            _tail.Reset();
            _ears.Reset();
        }

        /// <summary>Takes this frame's motion.</summary>
        /// <param name="dt">Seconds since the last call.</param>
        /// <param name="headingDeg">Where the body points (degrees, clockwise from above).</param>
        /// <param name="courseDeg">Where the body moves (degrees); ignored while it stands.</param>
        /// <param name="speed">Drawn ground speed, blocks per second.</param>
        /// <param name="springs">False on small devices: tail and ears follow without their own swing.</param>
        public void Step(float dt, float headingDeg, float courseDeg, float speed, bool springs = true)
        {
            if (dt <= 0f)
            {
                return;
            }

            Sense(dt, headingDeg, speed);

            float slow = Lerp(9f, 3.5f, Weight); // how quickly the body takes up a new lean, per second
            float k = 1f - (float)Math.Exp(-slow * dt);
            float leanMax = Lerp(9f, 3.5f, Weight);
            double sideways = speed * _turn * Math.PI / 180.0;
            float lean = Clamp((float)(-Math.Atan(sideways / Gravity) * 180.0 / Math.PI) * 0.8f, -leanMax, leanMax);
            LeanDeg += (lean - LeanDeg) * k;

            float push = Math.Abs(_push) < PushDeadZone ? 0f : _push - (Math.Sign(_push) * PushDeadZone);
            float nose = Clamp(-push * 1.3f, -5f, 7f) * Lerp(1f, 0.6f, Weight);
            NoseDeg += (nose - NoseDeg) * k;

            float course = speed > 0.3f ? Wrap(courseDeg - headingDeg) * 0.6f : 0f;
            float lead = Clamp(course + (_turn * 0.16f), -MaxHeadLead, MaxHeadLead);
            HeadLeadDeg += (lead - HeadLeadDeg) * (1f - (float)Math.Exp(-9f * dt));

            float hertz = Lerp(2.2f, 1f, Weight);
            float tail = Clamp(-_turn * 0.2f, -35f, 35f);
            float ears = Clamp(-push * 5f, -30f, 18f) - Clamp(speed * 2f, 0f, 10f);
            TailSwingDeg = _tail.Step(tail, hertz, springs ? 0.22f : 1f, dt);
            EarDeg = _ears.Step(ears, hertz * 1.6f, springs ? 0.3f : 1f, dt);
        }

        private void Sense(float dt, float headingDeg, float speed)
        {
            if (!_known)
            {
                _heading = headingDeg;
                _speed = speed;
                _known = true;
            }

            float k = 1f - (float)Math.Exp(-dt / SenseSeconds);
            float turn = Clamp(Wrap(headingDeg - _heading) / dt, -MaxTurn, MaxTurn);
            float push = Clamp((speed - _speed) / dt, -MaxPush, MaxPush);
            _turn += (turn - _turn) * k;
            _push += (push - _push) * k;
            _heading = headingDeg;
            _speed = speed;
        }

        private static float Wrap(float deg)
        {
            float d = deg % 360f;
            return d > 180f ? d - 360f : d < -180f ? d + 360f : d;
        }

        private static float Lerp(float a, float b, float t) => a + ((b - a) * t);

        private static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;
    }
}
