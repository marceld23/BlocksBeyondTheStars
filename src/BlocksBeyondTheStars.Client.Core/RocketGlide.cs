// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Numerics;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// #4919 (idea by Felix): the rule of the rocket hang glider, a jetpack and a wing on one back. One key flies it:
    /// <list type="bullet">
    /// <item><b>Jump held</b> — the rocket, exactly as strong as the jetpack.</item>
    /// <item><b>Jump let go high up</b> — the wing opens by itself after <see cref="FreeSeconds"/>. With the stick free the body
    /// hangs upright and sinks straight down, so a player who lets go over a roof lands on that roof. Forward lies down and
    /// glides, left and right drift, back brakes.</item>
    /// <item><b>Crouch held</b> — the wing folds: down fast, never faster than a landing that hurts nobody (<see cref="FallCap"/>).</item>
    /// <item><b>The energy runs out</b> — the wing opens, also while Jump is still held, and the rocket stays out until Jump was
    /// let go once (an ion storm refills the suit: rocket and wing would take turns every few frames).</item>
    /// </list>
    /// The wing opens in a REAL fall only: the rocket burned for <see cref="BurnSeconds"/> since the last ground, or the feet are
    /// <see cref="ArmDrop"/> under the take-off. A hop on flat ground keeps it folded. Without air there is no wing and no cap,
    /// only the rocket. Behind a panel the same rule runs with no input.
    /// <para>Ground vectors are (x, z). Unity-free; the client's own movement like every other on-foot move: the server drains
    /// the energy and checks what is worn.</para>
    /// </summary>
    public sealed class RocketGlide
    {
        /// <summary>A fall is real once the rocket burned this long (s) since the last ground …</summary>
        public const float BurnSeconds = 0.25f;

        /// <summary>… or once the feet are this far (blocks) under the take-off.</summary>
        public const float ArmDrop = 1.5f;

        /// <summary>How long (s) Jump must be free before the wing opens. If children find it opening too early or too late,
        /// change this number and <see cref="ClearBelow"/> only.</summary>
        public const float FreeSeconds = 0.35f;

        /// <summary>The wing opens only with more than this much free air (blocks) under the feet: a fall of five blocks is
        /// harmless on every world, and a hop stays a hop.</summary>
        public const float ClearBelow = 5f;

        /// <summary>The wing opens only in a fall faster than this, and sinks at it (blocks/s), the same on every world: gravity
        /// only decides how quickly a slower fall gets there.</summary>
        public const float SinkSpeed = 2.5f;

        /// <summary>How hard the open wing brakes a faster fall, blocks/s² (gravity is cancelled on top of it).</summary>
        public const float SinkBrake = 35f;

        /// <summary>The fastest fall with air around (blocks/s), and the share of the world's safe landing speed it never passes.</summary>
        public const float MaxFall = 10f, SafeShare = 0.9f;

        /// <summary>The glide with the stick full forward, and the drift to the side (blocks/s).</summary>
        public const float GlideSpeed = 10f, SideSpeed = 3f;

        /// <summary>How fast (blocks/s²) the glide gains speed, loses it with the stick free, and loses it with back held.</summary>
        public const float GlideAccel = 6f, BrakeAccel = 12f;

        /// <summary>How fast (blocks/s²) a glide's speed turns into the walk's once the wing is folded.</summary>
        public const float FoldAccel = 12f;

        /// <summary>The drift under the wing in a full gale (blocks/s downwind), as with the glider (#900).</summary>
        public const float WindDrift = 2.5f;

        private float _burned;    // rocket seconds since the last ground
        private float _free;      // how long Jump has been free
        private bool _spent;      // the energy ran out with Jump held: no rocket until Jump was let go
        private bool _refused;    // the server sees no wing: folded until the next ground
        private bool _flown;      // rocket or wing carried the body since the last ground
        private bool _easing;     // the wing was folded in flight: its speed still turns into the walk's
        private Vector2 _velocity;

        /// <summary>What carries the body.</summary>
        public enum Flight
        {
            /// <summary>Nothing: a hop, or a fall without air.</summary>
            None,

            /// <summary>The rocket burns.</summary>
            Rocket,

            /// <summary>The wing is open.</summary>
            Wing,

            /// <summary>A real fall with the wing folded, kept slow enough to land unharmed.</summary>
            Drop,
        }

        /// <summary>One frame of a body in the air.</summary>
        public struct Frame
        {
            public float Dt;

            /// <summary>The controls: Jump and Crouch held, the stick (right and forward positive). All free behind a panel.</summary>
            public bool Jump, Crouch;
            public float Side, Forward;

            /// <summary>Something else still throws the body up (the grav boots' jump): the rocket waits for its end.</summary>
            public bool Thrown;

            /// <summary>The suit energy left.</summary>
            public float Energy;

            /// <summary>The air here carries a wing.</summary>
            public bool Air;

            /// <summary>The vertical speed after this frame's gravity, and the gravity (blocks/s²).</summary>
            public float VerticalSpeed, Gravity;

            /// <summary>The rocket's push (blocks/s²) and the fastest rise it gives: the jetpack's.</summary>
            public float RocketAccel, MaxRise;

            /// <summary>The fastest landing that hurts nobody on this world.</summary>
            public float SafeFallSpeed;

            /// <summary>The height of the feet and of the place where they left the ground.</summary>
            public float FeetY, TakeoffY;

            /// <summary>The way the body faces (length 1), the speed it would walk at, the speed it really had in the frame
            /// before (a wall eats a glide; <see cref="GlideMomentum.Unslowed"/>), and the wind (length 1 in a full gale, zero under a roof).</summary>
            public Vector2 Facing, Walk, Actual, Wind;
        }

        /// <summary>What carried the body in the last frame.</summary>
        public Flight Now { get; private set; }

        /// <summary>The vertical speed after the last frame.</summary>
        public float VerticalSpeed { get; private set; }

        /// <summary>The level speed after the last frame.</summary>
        public Vector2 Velocity => _velocity;

        /// <summary>The flight is the rocket's and the wing's own: one of them carries the body, or it drops with the wing folded
        /// after one of them did. The grav boots end such a flight standing (#4918). A short fall off an edge, too low for the wing,
        /// is theirs, and so is a free fall without air.</summary>
        public bool Carries => Now is Flight.Rocket or Flight.Wing || (Now == Flight.Drop && _flown);

        /// <summary>The wing would have opened, but there is no air to carry it.</summary>
        public bool MissesAir { get; private set; }

        /// <summary>The fastest fall the wearer reaches where there is air: a landing at it costs no health on any world.</summary>
        public static float FallCap(float safeFallSpeed) => Math.Min(MaxFall, SafeShare * safeFallSpeed);

        /// <summary>The body has a hold (ground, water, a ladder, a wall, the rope, a seat, a train, free flight): the next fall
        /// starts anew. Only a Jump still held after the energy ran out is remembered.</summary>
        public void Held(bool jumpHeld)
        {
            Pause();
            _burned = 0f;
            _free = 0f;
            _refused = false;
            _flown = false;
            _spent &= jumpHeld;
        }

        /// <summary>Something else moves the body for a moment in the same flight (floating above the atmosphere line): rocket
        /// and wing are off, the flight is not over.</summary>
        public void Pause()
        {
            Now = Flight.None;
            MissesAir = false;
            _easing = false;
            _velocity = Vector2.Zero;
        }

        /// <summary>The server does not see a wing on this back: it stays folded until the next ground.</summary>
        public void Refuse() => _refused = true;

        /// <summary>One frame. <paramref name="clearBelow"/> measures the free air under the feet in blocks; it is asked only
        /// when everything else says the wing should open.</summary>
        public Flight Step(in Frame f, Func<float> clearBelow)
        {
            _free = f.Jump ? 0f : _free + f.Dt;
            _spent = f.Jump && (_spent || f.Energy <= 0f);
            bool rocket = f.Jump && !_spent && !f.Thrown;
            if (rocket)
            {
                _burned += f.Dt;
            }

            bool realFall = _burned >= BurnSeconds || f.FeetY < f.TakeoffY - ArmDrop;
            bool wing = !rocket && !f.Crouch && !_refused && WingCarries(f, realFall, clearBelow);
            Steer(f, wing);
            VerticalSpeed = rocket ? Math.Min(f.MaxRise, f.VerticalSpeed + (f.RocketAccel * f.Dt))
                : wing ? Sink(f.VerticalSpeed, f.Gravity, f.Dt) : f.VerticalSpeed;
            if (realFall && f.Air)
            {
                VerticalSpeed = Math.Max(VerticalSpeed, -FallCap(f.SafeFallSpeed));
            }

            Now = rocket ? Flight.Rocket : wing ? Flight.Wing : realFall && f.Air ? Flight.Drop : Flight.None;
            _flown |= rocket || wing;
            return Now;
        }

        /// <summary>The open wing's hold on a fall: a faster one is braked to the steady sink, a slower one falls on until it
        /// gets there — never pushed upward. Call after this frame's gravity.</summary>
        public static float Sink(float verticalSpeed, float gravity, float dt)
            => verticalSpeed < -SinkSpeed ? Math.Min(-SinkSpeed, verticalSpeed + ((SinkBrake + gravity) * dt)) : verticalSpeed;

        private bool WingCarries(in Frame f, bool realFall, Func<float> clearBelow)
        {
            bool wanted = realFall && f.VerticalSpeed < -SinkSpeed && (_free >= FreeSeconds || _spent || f.Energy <= 0f);
            MissesAir = wanted && !f.Air;
            return f.Air && (Now == Flight.Wing || (wanted && clearBelow() > ClearBelow));
        }

        /// <summary>The level speed: the walk's with the wing folded, a glide with momentum under it.</summary>
        private void Steer(in Frame f, bool wing)
        {
            bool was = Now == Flight.Wing;
            if (was || _easing)
            {
                _velocity = GlideMomentum.Kept(_velocity, f.Actual, 1f);
            }

            if (!wing)
            {
                _easing |= was;
                _velocity = _easing ? Towards(_velocity, f.Walk, FoldAccel * f.Dt) : f.Walk;
                _easing &= _velocity != f.Walk;
                return;
            }

            if (!was && !_easing)
            {
                _velocity = f.Walk; // it opens with the run the jump had
            }

            _easing = false;
            var right = new Vector2(f.Facing.Y, -f.Facing.X);
            var target = (f.Facing * (GlideSpeed * Math.Max(0f, f.Forward))) + (right * (SideSpeed * f.Side)) + (f.Wind * WindDrift);
            _velocity = Towards(_velocity, target, (f.Forward < 0f ? BrakeAccel : GlideAccel) * f.Dt);
        }

        private static Vector2 Towards(Vector2 from, Vector2 to, float step)
        {
            var way = to - from;
            float length = way.Length();
            return length <= step || length < 1e-6f ? to : from + (way * (step / length));
        }
    }
}
