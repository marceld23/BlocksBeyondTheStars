// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Client.Feel;

namespace BlocksBeyondTheStars.Client.People
{
    /// <summary>
    /// What goes on in one person's face and head (#4780, #4781): where it looks (<see cref="PersonAttention"/>), the face it makes, the
    /// tilt, the small nod of a listener and the slow shake of a no. It says what the figure is to show; the figure eases towards it.
    /// Free of Unity, so a whole village runs in a test.
    /// </summary>
    public sealed class PersonLife
    {
        /// <summary>A question leans the head this far, a child's a little further.</summary>
        public const float TiltDegrees = 8f, ChildTiltDegrees = 10f;

        /// <summary>A face at rest changes at most this often (seconds).</summary>
        public const float RestingFaceSeconds = 10f;

        /// <summary>A chat is over when no line has come for this long.</summary>
        public const float ChatEndsAfter = 4.4f;

        /// <summary>A reaction waits this long for its turn (<see cref="PersonReactionBudget"/>), then it is let go.</summary>
        public const float LongestWait = 1f;

        private const float PassingSeconds = 1.2f;

        private const float SmallNodSeconds = 0.55f, NodDepth = 8f, ShakeWidth = 20f;

        private readonly int _seed;
        private readonly bool _machine, _child;
        private PersonReaction _now, _next;
        private PersonBeat _beat;
        private bool _second;
        private float _beatLeft;
        private double _nextFrom;
        private PersonFace _rest;
        private double _restFrom = double.NegativeInfinity;
        private HeadMove _move;
        private float _moveTime;
        private bool _rigNod;
        private double _chatUntil = double.NegativeInfinity, _speaksUntil = double.NegativeInfinity;
        private bool _passing;
        private double _nodAt = double.PositiveInfinity, _thinkAt = double.PositiveInfinity;
        private int _rolls;

        public PersonLife(int seed, bool machine = false, bool child = false)
        {
            _seed = seed;
            _machine = machine;
            _child = child;
            Look = new PersonAttention(seed);
        }

        public PersonAttention Look { get; }

        /// <summary>The number (0 to 1) that sets this person apart from the others.</summary>
        public float Own => CreatureIdleActs.Roll(_seed, 0, 51);

        /// <summary>The face now.</summary>
        public PersonFace Face => _now.Rank != ReactionRank.None ? _beat.Face : _rest;

        /// <summary>What it reacts to now.</summary>
        public ReactionRank Reacts => _now.Rank;

        /// <summary>The tilt of the head, in degrees.</summary>
        public float Tilt { get; private set; }

        /// <summary>The look, with the small nod and the slow shake on it; NaN leaves the head to the figure's own pose.</summary>
        public float LookYaw { get; private set; }

        public float LookPitch { get; private set; }

        /// <summary>The one it chats with (the server's id), 0 = nobody.</summary>
        public int Partner { get; private set; }

        /// <summary>It is the one who speaks.</summary>
        public bool Speaking { get; private set; }

        /// <summary>One of two who chat: the one with the lower number may look at the player for a moment.</summary>
        public bool MayGlance { get; private set; }

        /// <summary>Something happens to it.</summary>
        public void React(in PersonReaction reaction, double now)
        {
            if (reaction.Rank == ReactionRank.None || reaction.Rank < _now.Rank || reaction.Rank < _next.Rank)
            {
                return;
            }

            _next = reaction;
            _nextFrom = now + (reaction.AtOnce ? 0f : 0.25f * Roll(61)); // a crowd does not move as one
        }

        /// <summary>It says a line to <paramref name="partner"/>, or hears one from them.</summary>
        public void Chats(int self, int partner, bool speaks, string line, double now)
        {
            bool begins = Partner != partner || _passing;
            _passing = false;
            float spoken = NpcReactionRules.SpokenSeconds(line);
            Partner = partner;
            Speaking = speaks;
            MayGlance = self < partner;
            _chatUntil = now + ChatEndsAfter + (0.2f * Own);
            _speaksUntil = now + spoken;
            _nodAt = speaks ? double.PositiveInfinity : now + (spoken * (0.5f + (0.3f * Roll(62))));
            _thinkAt = !speaks && NpcReactionRules.ToneOf(line) == LineTone.Question ? now + spoken : double.PositiveInfinity;
            Look.LineBegins(begins);
        }

        /// <summary>It nods to <paramref name="other"/> in passing: a glance and a small smile, no more.</summary>
        public void Passes(int other, double now)
        {
            if (Partner != 0)
            {
                return; // in a chat
            }

            Partner = other;
            Speaking = MayGlance = false;
            _passing = true;
            _chatUntil = now + PassingSeconds;
            Look.LineBegins(true);
            React(NpcReactionRules.PassingNod, now);
        }

        /// <summary>True once for every full nod: the figure has that one itself.</summary>
        public bool TakeNod()
        {
            bool nod = _rigNod;
            _rigNod = false;
            return nod;
        }

        /// <summary>One frame. <paramref name="resting"/>: the face of what it does now (<see cref="NpcMoodRules"/>).</summary>
        public void Step(double now, float dt, PersonGazeInput input, in PersonFace resting, PersonReactionBudget starts)
        {
            StepChat(now, input.Awake);
            StepReaction(now, dt, input.Awake, starts);
            if (now - _restFrom >= RestingFaceSeconds && (resting.Mood != _rest.Mood || resting.Strength != _rest.Strength))
            {
                _rest = resting;
                _restFrom = now;
            }

            input.Machine = _machine;
            input.Speaking = Speaking && now < _speaksUntil;
            input.MayGlance = MayGlance;
            if (Partner == 0)
            {
                input.Partner = default;
            }

            Look.Step(dt, input);
            StepMove(dt);
            bool own = !input.Awake || (input.Walking && Look.Target == PersonTarget.Around);
            LookYaw = own && _move != HeadMove.SlowShake ? float.NaN : (own ? 0f : Look.LookYaw) + MoveYaw;
            LookPitch = (own ? 0f : Look.LookPitch) + MovePitch;
            Tilt = input.Awake && _now.Rank != ReactionRank.None && _beat.Tilts
                ? (_child ? ChildTiltDegrees : TiltDegrees) * (CreatureIdleActs.Roll(_seed, 1, 52) < 0.5f ? -1f : 1f) : 0f;
        }

        private void StepChat(double now, bool awake)
        {
            if (Partner == 0)
            {
                return;
            }

            if (now >= _nodAt)
            {
                _nodAt = double.PositiveInfinity;
                Move(HeadMove.SmallNod);
            }

            if (now >= _thinkAt)
            {
                _thinkAt = double.PositiveInfinity;
                React(new PersonReaction(ReactionRank.Conversation, new PersonBeat(new PersonFace(FaceMood.Thinking), 0.7f)), now);
            }

            if (now >= _chatUntil || !awake)
            {
                Partner = 0;
                Speaking = false;
                Move(_passing ? HeadMove.None : HeadMove.SmallNod); // both of them: see you
                _passing = false;
            }
        }

        private void StepReaction(double now, float dt, bool awake, PersonReactionBudget starts)
        {
            if (!awake)
            {
                _now = _next = default;
                return;
            }

            if (_now.Rank != ReactionRank.None)
            {
                _beatLeft -= dt;
                if (_beatLeft <= 0f && !_second && _now.Then.Seconds > 0f)
                {
                    _second = true;
                    Begin(_now.Then);
                }
                else if (_beatLeft <= 0f)
                {
                    _now = default;
                }
            }

            if (_next.Rank == ReactionRank.None || now < _nextFrom)
            {
                return;
            }

            if (starts.Start(now, _next.AtOnce))
            {
                _now = _next;
                _next = default;
                _second = false;
                Begin(_now.First);
            }
            else if (now - _nextFrom > LongestWait)
            {
                _next = default;
            }
        }

        private void Begin(in PersonBeat beat)
        {
            _beat = beat;
            _beatLeft = beat.Seconds;
            Move(beat.Move);
        }

        private void Move(HeadMove move)
        {
            if (move == HeadMove.Nod)
            {
                _rigNod = true;
            }
            else if (move != HeadMove.None)
            {
                _move = move;
                _moveTime = 0f;
            }
        }

        private void StepMove(float dt)
        {
            _moveTime += dt;
            if (_moveTime >= (_move == HeadMove.SlowShake ? NpcReactionRules.ShakeSeconds : SmallNodSeconds))
            {
                _move = HeadMove.None;
            }
        }

        private float MoveYaw => _move != HeadMove.SlowShake ? 0f
            : ShakeWidth * (float)Math.Sin(_moveTime / NpcReactionRules.ShakeSeconds * Math.PI * 3.0);

        private float MovePitch => _move != HeadMove.SmallNod ? 0f
            : NodDepth * (float)Math.Sin(_moveTime / SmallNodSeconds * Math.PI);

        private float Roll(int salt) => CreatureIdleActs.Roll(_seed, _rolls++, salt);
    }
}
