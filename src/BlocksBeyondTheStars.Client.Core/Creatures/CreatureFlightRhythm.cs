// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// When a bird beats its wings and when it sails. Before this every flier beat without a break at one rate while its legs
    /// hung down as if it stood. Now the vertical speed decides: climbing it works hard and never stops, level it beats two or
    /// three times and glides a moment, sinking it holds its wings still. The beat itself has a quick stroke down and a slower
    /// one up, and the body rises a little on each one. Close above the ground a sinking bird flares: wings up and forward,
    /// body upright, feet reaching.
    /// <para>Each animal starts at its own point of the rhythm, so a flock never beats in step. Unity-free, covered by plain
    /// .NET tests.</para>
    /// </summary>
    public sealed class CreatureFlightRhythm
    {
        /// <summary>How high above the ground a landing bird starts to flare (blocks), before its size is added.</summary>
        public const float FlareHeight = 1.6f;

        private const float DownShare = 0.42f; // of the beat: the stroke that carries is the quick one
        private const float ClimbSpeed = 0.35f;
        private const float SinkSpeed = -0.6f;

        private readonly float _heavy;
        private float _phase;
        private float _beating = 1f; // 0 sailing … 1 beating
        private float _glideLeft;
        private int _beatsLeft = 2;
        private int _groups;

        /// <summary>The animal's own number.</summary>
        public int Seed { get; set; }

        /// <summary>The shoulder's angle over the beat: 1 at the top, −0.8 at the bottom; a sailing wing is held a little up.</summary>
        public float Stroke { get; private set; } = SailStroke;

        /// <summary>The outer wing, a fifth of a beat behind.</summary>
        public float Wrist { get; private set; } = SailStroke;

        /// <summary>0 … 1: how much of the full beat it uses.</summary>
        public float Strength { get; private set; }

        /// <summary>−1 … 1: the body up on the down-stroke, down on the up-stroke.</summary>
        public float Lift { get; private set; }

        /// <summary>0 … 1: braking before it lands.</summary>
        public float Flare { get; private set; }

        /// <summary>Where a sailing wing is held.</summary>
        public const float SailStroke = 0.18f;

        /// <summary>A flier of the given weight (0 light … 1 heavy) with its own point in the rhythm.</summary>
        public CreatureFlightRhythm(float heavy, int seed)
        {
            _heavy = heavy < 0f ? 0f : heavy > 1f ? 1f : heavy;
            Seed = seed;
            _phase = CreatureIdleActs.Roll(seed, 0, 21);
        }

        /// <summary>Beats per second: small wings hurry, big ones row.</summary>
        public float Rate => 4.4f + ((1.5f - 4.4f) * _heavy);

        /// <summary>One step of time.</summary>
        /// <param name="dt">Seconds since the last step.</param>
        /// <param name="climb">Vertical speed, blocks per second.</param>
        /// <param name="speed">Speed over the ground.</param>
        /// <param name="aboveGround">Blocks of air under it; a big number when unknown.</param>
        public void Step(float dt, float climb, float speed, float aboveGround)
        {
            if (dt <= 0f)
            {
                return;
            }

            bool landing = climb < -0.2f && aboveGround < FlareHeight + (1.2f * _heavy);
            Flare += ((landing ? 1f : 0f) - Flare) * (1f - (float)Math.Exp(-7f * dt));

            bool works = climb > ClimbSpeed || speed < 0.8f || landing;
            bool sails = !works && climb < SinkSpeed;
            float effort = works ? 1f : 0.75f;
            _phase += dt * Rate * (climb > ClimbSpeed ? 1.2f : 1f);
            if (_phase >= 1f)
            {
                _phase -= (float)Math.Floor(_phase);
                CountBeat(works, sails); // a beat is always finished before the wings are held still
            }

            if (_glideLeft > 0f)
            {
                _glideLeft = works ? 0f : _glideLeft - dt;
                _phase = 0f; // the next beat starts at its beginning
            }

            float on = _glideLeft > 0f ? 0f : 1f;
            _beating += (on - _beating) * (1f - (float)Math.Exp(-9f * dt));
            Strength = effort * _beating;
            Stroke = SailStroke + ((Beat(_phase) - SailStroke) * Strength);
            Wrist = SailStroke + ((Beat(_phase - 0.18f) - SailStroke) * Strength);
            Lift = -Beat(_phase - 0.1f) * Strength;
        }

        /// <summary>The wing over one beat: from the top quickly down, slowly up again.</summary>
        public static float Beat(float phase)
        {
            float p = phase - (float)Math.Floor(phase);
            float turn = p < DownShare ? 0.5f * p / DownShare : 0.5f + (0.5f * (p - DownShare) / (1f - DownShare));
            return 0.1f + (0.9f * (float)Math.Cos(turn * 2.0 * Math.PI));
        }

        private void CountBeat(bool works, bool sails)
        {
            if (works)
            {
                _beatsLeft = 2;
                return;
            }

            if (!sails && --_beatsLeft > 0)
            {
                return;
            }

            _groups++;
            _beatsLeft = 2 + (int)(2f * CreatureIdleActs.Roll(Seed, _groups, 22));
            _glideLeft = (0.5f + (0.9f * CreatureIdleActs.Roll(Seed, _groups, 23))) * (sails ? 1.6f : 1f) * (1f + (0.5f * _heavy));
        }
    }
}
