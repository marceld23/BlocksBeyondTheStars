// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client.People
{
    /// <summary>
    /// Where somebody looks (#4780): short looks with breaks instead of a stare. The eyes go first, the head follows a tenth of a
    /// second later, a far look takes the upper body along, and the feet are the server's (they come last). Who chats looks at the
    /// partner most of the time, more while listening than while speaking; in a talk with the player there are longer looks with short
    /// glances aside; a player who only passes by gets a look of two or three seconds and then a break, in which the slow look around
    /// goes past them. A machine turns evenly and never glances.
    /// <para>Pure display and free of Unity: the times come from the person's own number, not from chance, so the same person looks at
    /// the same moments on every run. The pattern is <see cref="CreatureAttention"/>.</para>
    /// </summary>
    public sealed class PersonAttention
    {
        /// <summary>The furthest the head turns to a side.</summary>
        public const float MaxYaw = AvatarGestures.LookYawLimit;

        /// <summary>The furthest it goes up or down.</summary>
        public const float MaxPitch = AvatarGestures.LookPitchLimit;

        /// <summary>How far the neck itself turns, on top of the upper body.</summary>
        private const float FreeNeck = 60f;

        /// <summary>The furthest the eyes turn in the head, sideways and up or down.</summary>
        public const float MaxEyeYaw = 14f, MaxEyePitch = 6f;

        /// <summary>From this far round on the upper body goes along, up to <see cref="MaxTurn"/>.</summary>
        public const float TurnFrom = 35f;

        public const float MaxTurn = HeadLimits.BodyTurn;

        /// <summary>How fast a head goes to somebody (degrees per second); a machine's goes evenly.</summary>
        public const float HeadSpeed = 220f, MachineSpeed = 90f;

        /// <summary>The figure's own ease of the look, per second (<c>AvatarHead</c>): it draws a head a little behind what it is
        /// told.</summary>
        public const float RigEase = 8f;

        /// <summary>A slow look around keeps this far (degrees) from a player close by whom it does not look at; nearer it would read as
        /// one more stare. One who has walked closer to it than <see cref="Caught"/> for half a second makes it look elsewhere.</summary>
        public const float KeepOff = 22f, Caught = 17f;

        // How far it looks to the sides: when nothing is there, when it has to look past somebody, and a machine.
        private const float AroundYaw = 25f, AroundPastSomebody = 40f, MachineAround = 30f;

        /// <summary>One short look at the player from one of two who chat.</summary>
        public const float GlanceSeconds = 0.8f;

        private readonly int _seed;
        private int _rolls;
        private float _hold;       // seconds the look or the glance aside still lasts
        private float _rest;       // seconds until the next look at a player close by
        private bool _fresh = true; // the next look at the one it talks to begins now, without a glance aside
        private bool _aside;       // the eyes are off the one it talks to for a moment
        private float _asideYaw, _asidePitch;
        private float _aroundYaw, _aroundPitch, _aroundLeft, _caught;
        private bool _rightSide;   // a machine: which side it looks to now
        private float _delay;      // the eyes have gone, the head not yet
        private float _wantYaw, _wantPitch;
        private float _toldYaw, _toldPitch;
        private bool _glanced;     // this chat has had its look at the player

        public PersonAttention(int seed) => _seed = seed;

        /// <summary>What it looks at now. <see cref="PersonTarget.Player"/> only while a look lasts.</summary>
        public PersonTarget Target { get; private set; }

        /// <summary>How far the clothes let the neck turn (<see cref="HeadLimits.Turn(HeadWear)"/>); the eyes do the rest.</summary>
        public float Neck { get; set; } = FreeNeck;

        /// <summary>How far the upper body goes along at most (<see cref="HeadLimits.UpperTurn"/>).</summary>
        public float BodyTurn { get; set; } = MaxTurn;

        /// <summary>It looks at the player, or would like to: it needs a place for that.</summary>
        public bool WantsPlayer { get; private set; }

        /// <summary>Its head and eyes are on the player.</summary>
        public bool AtPlayer { get; private set; }

        /// <summary>The look the figure is told (degrees, + right and + down).</summary>
        public float LookYaw => _toldYaw;

        public float LookPitch => _toldPitch;

        /// <summary>Where the drawn head is, behind the told look.</summary>
        public float HeadYaw { get; private set; }

        public float HeadPitch { get; private set; }

        /// <summary>The eyes in the head, -1 to 1: to its right, up.</summary>
        public float EyeX { get; private set; }

        public float EyeY { get; private set; }

        /// <summary>The turn of the upper body against the hips.</summary>
        public float UpperTurn { get; private set; }

        /// <summary>Somebody begins to say a line, to it or it itself: both look at each other first.</summary>
        public void LineBegins(bool newChat)
        {
            _fresh = true;
            _glanced &= !newChat;
        }

        /// <summary>One step of time.</summary>
        public void Step(float dt, in PersonGazeInput now)
        {
            if (dt <= 0f)
            {
                return;
            }

            var before = Target;
            var first = PersonGazeTargets.Pick(now, before);
            StepLook(dt, now, first, before);

            float speed = now.Machine ? MachineSpeed : HeadSpeed;
            float yaw, pitch;
            switch (Target)
            {
                case PersonTarget.Work: (yaw, pitch) = (now.Work.Yaw, now.Work.Pitch); break;
                case PersonTarget.Loud: (yaw, pitch) = (now.Loud.Yaw, now.Loud.Pitch); break;
                case PersonTarget.Partner: (yaw, pitch) = (now.Partner.Yaw, now.Partner.Pitch); break;
                case PersonTarget.Talk:
                case PersonTarget.Player: (yaw, pitch) = (now.Player.Yaw, now.Player.Pitch); break;
                case PersonTarget.Around when !now.Walking:
                    StepAround(dt, now, begins: before != PersonTarget.Around);
                    (yaw, pitch) = (_aroundYaw, _aroundPitch);
                    speed = before == PersonTarget.Around || now.Machine ? (now.Machine ? 25f : 45f) : speed;
                    break;
                default: (yaw, pitch) = (0f, 0f); break; // asleep, or walking: straight ahead
            }

            StepHead(dt, now, Clamp(yaw, MaxYaw + MaxEyeYaw), Clamp(pitch, MaxPitch), speed);
        }

        /// <summary>Who gets the look now: the first one, or for the player only while a look lasts.</summary>
        private void StepLook(float dt, in PersonGazeInput now, PersonTarget first, PersonTarget before)
        {
            WantsPlayer = AtPlayer = false;
            _hold -= dt;
            _rest = now.Player.Valid ? _rest - dt : 0.3f + (1.2f * Peek(21)); // the first look comes soon after somebody has come near
            switch (first)
            {
                case PersonTarget.Partner:
                    if (GlancesAtPlayer(now, before))
                    {
                        Target = PersonTarget.Player;
                        AtPlayer = true;
                        return;
                    }

                    // The one who speaks looks at the other about six tenths of the time, the one who listens most of it.
                    StepAside(now.Speaking ? 1.4f : 2.5f, now.Speaking ? 0.8f : 1.5f, now.Speaking ? 0.9f : 0.4f, now.Speaking ? 0.6f : 0.3f,
                        before != PersonTarget.Partner, now.Machine);
                    break;
                case PersonTarget.Talk:
                    WantsPlayer = true;
                    AtPlayer = now.Granted;
                    if (!now.Granted)
                    {
                        first = PersonTarget.Around;
                        _aside = false;
                    }
                    else if (now.Greets && !now.Talks)
                    {
                        _aside = false;
                        _fresh = true;
                    }
                    else
                    {
                        StepAside(3f, 2f, 0.4f, 0.5f, before != PersonTarget.Talk, now.Machine);
                    }

                    break;
                case PersonTarget.Player:
                    first = LooksAtPassing(now, before) ? PersonTarget.Player : PersonTarget.Around;
                    break;
                default:
                    _aside = false;
                    break;
            }

            Target = first;
        }

        /// <summary>A player close by: when the break is over it asks for a place, looks for a while, and rests again.</summary>
        private bool LooksAtPassing(in PersonGazeInput now, PersonTarget before)
        {
            _aside = false;
            bool looking = before == PersonTarget.Player && _hold > 0f && now.Granted;
            if (!looking && before == PersonTarget.Player)
            {
                _rest = (now.Machine ? 6f : 4f) + (6f * Roll(22));
                return false;
            }

            if (!looking && _rest <= 0f && now.Granted)
            {
                _hold = (now.Machine ? 3.5f : 1.5f) + (2f * Roll(23));
                looking = true;
            }

            WantsPlayer = looking || _rest <= 0f;
            AtPlayer = looking;
            return looking;
        }

        /// <summary>One of two who chat looks at the player once, for a moment, while the other one speaks.</summary>
        private bool GlancesAtPlayer(in PersonGazeInput now, PersonTarget before)
        {
            if (before == PersonTarget.Player && _glanced)
            {
                WantsPlayer = _hold > 0f && now.Player.Valid;
                return WantsPlayer;
            }

            if (_glanced || !now.MayGlance || now.Speaking || now.Machine || !now.Player.Valid || now.Player.Distance > 3f
                || Math.Abs(now.Player.Yaw) > PersonGazeTargets.TakeUpDeg)
            {
                return false;
            }

            WantsPlayer = true;
            if (!now.Granted)
            {
                return false;
            }

            _glanced = true;
            _hold = GlanceSeconds;
            return true;
        }

        /// <summary>Looks at the other for a while, then aside for a moment, and again.</summary>
        private void StepAside(float at, float atMore, float off, float offMore, bool begins, bool machine)
        {
            begins |= _fresh;
            _fresh = false;
            if (_hold > 0f && !begins)
            {
                return;
            }

            _aside = !_aside && !begins && !machine;
            _hold = _aside ? off + (offMore * Roll(24)) : at + (atMore * Roll(25));
            if (_aside)
            {
                _asideYaw = (Roll(26) < 0.5f ? -1f : 1f) * (12f + (8f * Roll(27)));
                _asidePitch = -3f + (9f * Roll(28));
            }
        }

        /// <summary>A slow look around: a point a little to a side, for some seconds, then another one, and never the player
        /// (<see cref="KeepOff"/>). A machine goes from one side to the other. After a look at somebody it <paramref name="begins"/> with
        /// a new point.</summary>
        private void StepAround(float dt, in PersonGazeInput now, bool begins)
        {
            _caught = now.Player.Valid && Math.Abs(_aroundYaw - now.Player.Yaw) < Caught ? _caught + dt : 0f;
            _aroundLeft -= dt;
            if (_aroundLeft > 0f && !begins && _caught < 0.5f)
            {
                return;
            }

            _caught = 0f;
            _rightSide = !_rightSide;
            _aroundLeft = (now.Machine ? 5f : 3f) + (3f * Roll(31));
            bool past = now.Player.Valid && Math.Abs(now.Player.Yaw) < AroundYaw + KeepOff;
            float reach = Math.Min(Neck, now.Machine ? MachineAround : past ? AroundPastSomebody : AroundYaw);
            _aroundYaw = AroundAt(!now.Machine ? Roll(32) : _rightSide ? 1f : 0f, reach, now.Player);
            _aroundPitch = now.Machine ? 0f : ((2f * Roll(33)) - 1f) * 5f;
        }

        /// <summary>The point <paramref name="k"/> (0 to 1, from left to right) of what lies within <paramref name="reach"/> degrees to both
        /// sides, without the room round the player.</summary>
        private static float AroundAt(float k, float reach, in PersonSight player)
        {
            float left = 2f * reach, right = 0f;
            if (player.Valid)
            {
                left = Math.Max(0f, Math.Min(left, player.Yaw - KeepOff + reach));
                right = Math.Max(0f, Math.Min(2f * reach, reach - player.Yaw - KeepOff));
            }

            float at = k * (left + right);
            return at <= left && left > 0f ? at - reach : reach - (left + right - at);
        }

        private void StepHead(float dt, in PersonGazeInput now, float yaw, float pitch, float speed)
        {
            // Somewhere else: the eyes go at once, the head a tenth of a second later.
            if (Math.Abs(yaw - _wantYaw) > 8f + (speed * dt) && _delay <= -0.3f)
            {
                _delay = 0.08f + (0.07f * Roll(41));
            }

            _wantYaw = yaw;
            _wantPitch = pitch;
            float left = dt;
            if (_delay > 0f)
            {
                left = Math.Max(0f, dt - _delay); // a long frame spans the pause and the turn
            }

            _delay -= dt;
            float aside = _aside ? 0.4f : 0f; // a glance aside is mostly the eyes'
            float headYaw = Clamp(yaw + (_asideYaw * aside), Math.Min(MaxYaw, Neck + BodyTurn)), headPitch = Clamp(pitch + (_asidePitch * aside), MaxPitch);
            _toldYaw = Towards(_toldYaw, headYaw, speed * left);
            _toldPitch = Towards(_toldPitch, headPitch, speed * 0.6f * left);

            float ease = 1f - (float)Math.Exp(-RigEase * dt);
            HeadYaw += (_toldYaw - HeadYaw) * ease;
            HeadPitch += (_toldPitch - HeadPitch) * ease;

            float beyond = Math.Abs(headYaw) - Math.Min(TurnFrom, Neck);
            bool turns = Target != PersonTarget.Around && !now.Walking && beyond > 0f;
            UpperTurn = turns ? Math.Sign(headYaw) * Math.Min(BodyTurn, beyond) : 0f;

            float eyeYaw = yaw + (_aside ? _asideYaw : 0f) - HeadYaw, eyePitch = pitch + (_aside ? _asidePitch : 0f) - HeadPitch;
            EyeX = now.Machine || !now.Awake ? 0f : Clamp(eyeYaw / MaxEyeYaw, 1f);
            EyeY = now.Machine || !now.Awake ? 0f : Clamp(-eyePitch / MaxEyePitch, 1f);
        }

        /// <summary>A number of its own in [0, 1), the next one with every call.</summary>
        private float Roll(int salt) => CreatureIdleActs.Roll(_seed, _rolls++, salt);

        /// <summary>The same, without using it up.</summary>
        private float Peek(int salt) => CreatureIdleActs.Roll(_seed, _rolls, salt);

        private static float Towards(float from, float to, float step)
            => Math.Abs(to - from) <= step ? to : from + (Math.Sign(to - from) * step);

        private static float Clamp(float v, float limit) => v < -limit ? -limit : v > limit ? limit : v;
    }
}
