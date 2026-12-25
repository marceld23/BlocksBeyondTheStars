// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>What the idle acts need to know about this moment.</summary>
    public struct CreatureIdleMoment
    {
        /// <summary>The animal stands (its feet do not walk).</summary>
        public bool Still;

        /// <summary>Nothing more important has it: it does not beg, lurk, sleep, stare or greet.</summary>
        public bool Free;

        /// <summary>Seconds on the world's clock, the same on every client.</summary>
        public double Clock;

        /// <summary>What it does most.</summary>
        public CreatureMood Mood;

        /// <summary>The acts it may show now (<see cref="CreatureIdleActs.AllowedFor"/>).</summary>
        public int Can;

        /// <summary>Whether there is something to eat at its feet — asked once, when the animal is about to eat.</summary>
        public Func<bool>? Food;
    }

    /// <summary>
    /// Runs the idle acts of one animal: the first small one about a second after it stops, then one after another with a
    /// short rest between. When the animal walks on, the running act is let go within a third of a second — the head comes up
    /// while the legs already walk — and an animal that was eating goes on chewing for a moment.
    /// <para>Which act comes next is worked out from the animal's own seed and the world's clock, so two players who watch the
    /// same animal see the same thing, without a message.</para>
    /// </summary>
    public sealed class CreatureIdleActor
    {
        /// <summary>The world clock is counted in steps of this many seconds when an act is picked.</summary>
        public const double SlotSeconds = 4.0;

        private const float FadeIn = 0.15f;
        private const float FadeOut = 0.28f;
        private const float ChewOn = 1.6f;

        private float _t;
        private float _length;
        private float _weight;
        private float _wait = -1f;
        private float _standing;
        private float _chewing;   // seconds of chewing left after an eating animal walked on
        private float _chewClock;
        private float _side = 1f;
        private bool _leaving;
        private bool _chewSound;
        private long _slot = long.MinValue;
        private int _inSlot;
        private CreatureAct _last;

        /// <summary>The animal's own number (<see cref="CreatureIdleActs.SeedOf"/>).</summary>
        public int Seed { get; set; }

        /// <summary>What it is doing.</summary>
        public CreatureAct Act { get; private set; }

        /// <summary>The side it does it on: +1 right, −1 left.</summary>
        public float Side => _side;

        /// <summary>How long it has been standing.</summary>
        public float Standing => _standing;

        /// <summary>0 … 1: how much of the act shows.</summary>
        public float Weight => _weight;

        /// <summary>An animal with the given number.</summary>
        public CreatureIdleActor(int seed) => Seed = seed;

        /// <summary>One step of time.</summary>
        public void Step(float dt, in CreatureIdleMoment now)
        {
            if (dt <= 0f)
            {
                return;
            }

            _chewClock += dt;
            _chewing = Math.Max(0f, _chewing - dt);
            _standing = now.Still ? _standing + dt : 0f;
            if (!now.Still || !now.Free)
            {
                Leave();
                _wait = -1f; // the next stop starts afresh
            }

            if (Act != CreatureAct.None)
            {
                Run(dt);
                return;
            }

            if (!now.Still || !now.Free || now.Can == 0)
            {
                return;
            }

            long slot = (long)Math.Floor(now.Clock / SlotSeconds);
            if (_wait < 0f)
            {
                _wait = 0.6f + CreatureIdleActs.Roll(Seed, slot, 1);
            }

            _wait -= dt;
            if (_wait <= 0f)
            {
                Begin(slot, now);
            }
        }

        /// <summary>The pose of this moment, already faded.</summary>
        public CreatureActPose Pose() => PoseAt(0f);

        /// <summary>The pose <paramref name="late"/> seconds ago — the second and third head of an animal follow the first.</summary>
        public CreatureActPose PoseAt(float late)
        {
            var pose = CreatureIdleActs.Pose(Act, _t - late, _length, _side).Scaled(_weight);
            if (_chewing > 0f)
            {
                pose.Jaw = Math.Max(pose.Jaw, CreatureIdleActs.ChewDeg(_chewClock) * Math.Min(1f, _chewing * 3f));
            }

            return pose;
        }

        /// <summary>True once each time the animal starts to nibble and once when it looks up and chews — the moment for the
        /// chewing sound, so it is heard when the jaw moves.</summary>
        public bool TakeChew()
        {
            bool chew = _chewSound;
            _chewSound = false;
            return chew;
        }

        /// <summary>Drops everything at once (a teleport, a rig that was switched off).</summary>
        public void Reset()
        {
            Act = CreatureAct.None;
            _weight = 0f;
            _wait = -1f;
            _standing = 0f;
            _chewing = 0f;
            _leaving = false;
            _chewSound = false;
        }

        private void Begin(long slot, in CreatureIdleMoment now)
        {
            // Several short acts can fall into one step of the clock; counting them there (and not over the animal's whole
            // life) keeps two players who came at different times on the same act.
            _inSlot = slot == _slot ? (_inSlot + 1) & 7 : 0;
            _slot = slot;
            long moment = (slot * 8) + _inSlot;
            var act = CreatureIdleActs.Pick(Seed, moment, now.Mood, now.Can, _standing, _last);
            if (act == CreatureAct.Eat && now.Food != null && !now.Food())
            {
                act = CreatureAct.Sniff; // bare rock: it looks for something and finds nothing
            }

            Act = act;
            _last = act;
            _t = 0f;
            _weight = 0f;
            _leaving = false;
            _length = CreatureIdleActs.Length(act, CreatureIdleActs.Roll(Seed, moment, 5));
            _side = CreatureIdleActs.Roll(Seed, moment, 7) < 0.5f ? -1f : 1f;
            _wait = 0.7f + (2.4f * CreatureIdleActs.Roll(Seed, moment, 9)); // the rest after it
        }

        private void Run(float dt)
        {
            float before = _t;
            _t += dt;
            _weight = _leaving ? Math.Max(0f, _weight - (dt / FadeOut)) : Math.Min(1f, _weight + (dt / FadeIn));
            if (Act == CreatureAct.Eat && !_leaving)
            {
                float down = _length * CreatureIdleActs.EatDownShare;
                _chewSound |= Passed(before, _t, 0.9f) || Passed(before, _t, down + 0.3f);
            }

            if (_t >= _length || (_leaving && _weight <= 0f))
            {
                Act = CreatureAct.None;
                _weight = 0f;
                _leaving = false;
            }
        }

        private void Leave()
        {
            if (Act == CreatureAct.None || _leaving)
            {
                return;
            }

            _leaving = true;
            if (Act == CreatureAct.Eat && _t > 1f)
            {
                _chewing = ChewOn;
            }
        }

        private static bool Passed(float before, float after, float mark) => before < mark && after >= mark;
    }
}
