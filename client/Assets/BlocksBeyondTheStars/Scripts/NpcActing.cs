// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.People;
using BlocksBeyondTheStars.Networking.Messages;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>What <see cref="NpcView"/> knows about a villager this frame, for <see cref="NpcActing"/>.</summary>
    internal struct NpcSituation
    {
        /// <summary>The way its body faces, in degrees.</summary>
        public float BodyYaw;

        /// <summary>The player, as seen from its head; not valid when too far away or not to be seen (over there, behind a wall).</summary>
        public PersonSight Player;

        /// <summary>Where a shot comes from: the player, however far. The server does not say who fired it.</summary>
        public PersonSight Noise;

        /// <summary>The one it chats with (<see cref="NpcActing.Partner"/>).</summary>
        public PersonSight Partner;

        /// <summary>The dialogue window shows its words.</summary>
        public bool InDialogue;

        /// <summary>It aims its bow.</summary>
        public bool Aims;

        public bool Awake;

        /// <summary>On its feet, not on a chair, in bed or aboard a train.</summary>
        public bool Stands;

        public string ActivityKey;
    }

    /// <summary>
    /// One villager's looks and faces (#4780, #4781): passes what happens to it to its <see cref="PersonLife"/>, where the rules are, and
    /// shows on the figure what comes out: the head, the eyes, the upper body, the face, and small steps while the body turns. The
    /// places to look at the player and the faces that change in a second are shared by all villagers.
    /// </summary>
    internal sealed class NpcActing
    {
        private const float SightSeconds = 0.5f, WorkSeconds = 0.9f, WalkingSpeed = 0.25f, SilentWords = 3f;

        private static readonly PersonGazeBudget Looking = new PersonGazeBudget();
        private static readonly PersonReactionBudget Starts = new PersonReactionBudget();

        private readonly int _id;
        private readonly bool _child;
        private readonly PersonLife _life;
        private readonly PlayerAvatar _avatar;
        private Vector3 _at;
        private float _speed, _yaw = float.NaN, _turning;
        private double _greetsUntil, _worksUntil;
        private bool _serves, _sees = true;
        private float _sightAt;

        public NpcActing(int id, int seed, PlayerAvatar avatar, bool machine, bool child)
        {
            _id = id;
            _child = child;
            _avatar = avatar;
            _life = new PersonLife(seed, machine, child);
        }

        /// <summary>The one it chats with, 0 = nobody.</summary>
        public int Partner => _life.Partner;

        /// <summary>A new bubble over its head; <paramref name="text"/> as it is shown.</summary>
        public void Greets(NpcGreeting m, byte gesture, string text, double now)
        {
            if (m.Kind != NpcGreetingKinds.Chatter && m.Kind != NpcGreetingKinds.Alert)
            {
                _greetsUntil = now + NpcReactionRules.GreetingSeconds;
                _serves = m.Kind == NpcGreetingKinds.Addressed;
            }

            _life.React(NpcReactionRules.Greeting(m.Kind, gesture, text, m.Face, _child), now);
        }

        /// <summary>It says a line to a neighbour, or hears one.</summary>
        public void Chats(int partner, bool speaks, string line, double now) => _life.Chats(_id, partner, speaks, line, now);

        /// <summary>It nods to somebody in passing.</summary>
        public void Passes(int other, double now) => _life.Passes(other, now);

        /// <summary>A gesture without a line.</summary>
        public void Gestures(byte gesture, double now) => _life.React(NpcReactionRules.Gesture(gesture, _child), now);

        /// <summary>A line of the dialogue window.</summary>
        public void Says(string text, byte mark, bool opening, double now) => _life.React(NpcReactionRules.Dialogue(text, mark, opening), now);

        /// <summary>A trade with the player, done or refused.</summary>
        public void Trades(bool done, double now)
        {
            _greetsUntil = now + NpcReactionRules.GreetingSeconds;
            _life.React(done ? NpcReactionRules.TradeDone : NpcReactionRules.TradeRefused, now);
        }

        /// <summary>It swings its tool: the eyes go to the hand.</summary>
        public void Works(double now) => _worksUntil = now + WorkSeconds;

        /// <summary>A bubble without a voice (too many talk already) still moves the mouth.</summary>
        public void SaysSilently(int letters) => _avatar.Talk(Mathf.Min(SilentWords, 0.045f * letters));

        /// <summary>One frame.</summary>
        public void Step(GameBootstrap game, in NpcSituation s, double now, float dt)
        {
            StepBody(s, dt);
            bool menu = game != null && game.MenuOpen;
            _serves &= menu || now < _greetsUntil;
            var input = new PersonGazeInput
            {
                Partner = s.Partner,
                Player = s.Player,
                Talks = s.InDialogue || (_serves && menu),
                Greets = now < _greetsUntil,
                Awake = s.Awake,
                Walking = s.Stands && _speed > WalkingSpeed,
            };
            if (s.Aims)
            {
                input.Work = new PersonSight(0f, 0f, 1f);
            }
            else if (now < _worksUntil && !input.Talks && !input.Greets)
            {
                input.Work = new PersonSight(10f, 20f, 0.6f);
            }

            if (_avatar.LooksUp || _life.Reacts == ReactionRank.Startle)
            {
                // The body turns to the bang, the head goes up with the firework; on a chair only the head can go to the bang.
                input.Loud = s.Stands || _avatar.LooksUp || !s.Noise.Valid ? new PersonSight(0f, 0f, 1f) : s.Noise;
            }

            var look = _life.Look;
            look.Neck = _avatar.NeckTurn;
            look.BodyTurn = _avatar.UpperBodyTurnLimit;
            if (look.WantsPlayer && input.Player.Valid)
            {
                input.Granted = (input.Talks || SeesPlayer(game)) && Looking.Ask(Time.frameCount, _id, input.Player.Distance, input.Talks, input.Greets);
            }

            float day = game != null ? game.LocalTimeOfDay : 0.5f;
            _life.Step(now, dt, input, NpcMoodRules.Lasting(s.ActivityKey, NpcMoodRules.Late(day, _life.Own)), Starts);
            Show(look);
        }

        private void Show(PersonAttention look)
        {
            _avatar.SetLookYaw(_life.LookYaw);
            _avatar.SetLookPitch(_life.LookPitch);
            _avatar.SetUpperBodyTurn(look.UpperTurn);
            _avatar.SetHeadTilt(_life.Tilt);
            _avatar.Face.Glance(look.EyeX, look.EyeY);
            _avatar.Face.SetMood(_life.Face.Mood, _life.Face.Strength, _life.Face.Brows);
            if (_life.TakeNod())
            {
                _avatar.Nod();
            }
        }

        /// <summary>How fast it walks, and the small steps of a turn on the spot.</summary>
        private void StepBody(in NpcSituation s, float dt)
        {
            var at = _avatar.transform.position;
            if (dt > 0f && !float.IsNaN(_yaw))
            {
                float ease = 1f - Mathf.Exp(-8f * dt);
                var way = at - _at;
                way.y = 0f;
                _speed = Mathf.Lerp(_speed, s.Stands ? Mathf.Min(way.magnitude / dt, 5f) : 0f, ease);
                _turning = Mathf.Lerp(_turning, s.Stands ? Mathf.Abs(Mathf.DeltaAngle(_yaw, s.BodyYaw)) / dt : 0f, ease);
                _avatar.SetTurnStep(TurnSteps.Speed(Mathf.Min(_turning, 360f)));
            }

            _at = at;
            _yaw = s.BodyYaw;
        }

        /// <summary>No wall stands between its eyes and the player; asked twice a second at most.</summary>
        private bool SeesPlayer(GameBootstrap game)
        {
            if (Time.unscaledTime >= _sightAt && game?.World != null)
            {
                _sightAt = Time.unscaledTime + SightSeconds;
                var eyes = _avatar.transform.position + (Vector3.up * (1.6f * _avatar.transform.localScale.y));
                var player = game.PlayerPosition + (Vector3.up * 1.5f);
                _sees = SightLine.Clear((x, y, z) => Blocks(game, x, y, z), eyes.x, eyes.y, eyes.z, player.x, player.y, player.z);
            }

            return _sees;
        }

        private static bool Blocks(GameBootstrap game, int x, int y, int z)
        {
            var id = game.World.GetBlock(x, y, z);
            if (id.IsAir)
            {
                return false;
            }

            var def = game.Content?.BlockById(id);
            return def == null || def.Solid;
        }
    }
}
