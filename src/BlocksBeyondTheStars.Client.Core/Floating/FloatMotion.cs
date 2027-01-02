// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Numerics;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Client.Floating
{
    /// <summary>Where one stone is this frame, from the middle of the pattern.</summary>
    public readonly struct FloatPose
    {
        public FloatPose(Vector3 at, Quaternion turn, float scale, int glow)
        {
            At = at;
            Turn = turn;
            Scale = scale;
            Glow = glow;
        }

        public Vector3 At { get; }

        public Quaternion Turn { get; }

        /// <summary>1 = full size; less while the stones gather or fly apart.</summary>
        public float Scale { get; }

        /// <summary>How bright its signs are: 0 (spent) … <see cref="FloatMotion.GlowLevels"/> − 1 (this one shoots next, or it works).</summary>
        public int Glow { get; }
    }

    /// <summary>
    /// What the stones of a floating item do (#4928), from the frame times alone: they hang and bob a little, the ring turns slowly, a
    /// shot is one stone kicking back and going dark until the pause is over while the ring turns the next one into its place, a drill's
    /// rings turn against each other while it digs, a scanner's eye opens, a pump's stones run along the stream.
    /// <para>With Reduced effects (<c>calm</c>) no stone ever moves: the glow alone says what happens.</para>
    /// The same frames give the same picture, and a frame allocates nothing.
    /// </summary>
    public sealed class FloatMotion
    {
        /// <summary>How many steps of brightness there are.</summary>
        public const int GlowLevels = 4;

        /// <summary>Shots closer together than this belong to one press: a weapon with several targets.</summary>
        public const float SamePress = 0.12f;

        /// <summary>A weapon stays forward this long after its last shot.</summary>
        public const float ForwardHold = 0.6f;

        private const float ForwardIn = 0.12f, ForwardOut = 0.35f, RingTurn = 0.12f, RingDrift = 12f;
        private const float KickSeconds = 0.18f, KickBack = 0.05f, WorkIn = 0.15f, WorkOut = 0.35f;
        private const float ConeIdle = 12f, ConeSpeed = 360f, PumpSpeed = 120f, Bob = 0.004f;
        private const float Spent = 1e6f;

        private readonly float[] _sinceFired;
        private readonly float[] _groupTurn;
        private float _time, _turn, _owed, _sinceShot = Spent, _forward, _workLeft, _work, _flow;
        private bool _calm;

        public FloatMotion(FloatPattern pattern)
        {
            Pattern = pattern;
            _groupTurn = new float[pattern.Groups];
            _sinceFired = new float[pattern.Stones.Count];
            for (int i = 0; i < _sinceFired.Length; i++)
            {
                _sinceFired[i] = Spent;
            }
        }

        public FloatPattern Pattern { get; }

        /// <summary>The weapon's pause between two presses, seconds: as long as a stone stays dark.</summary>
        public float Pause { get; set; } = 0.5f;

        /// <summary>The stone that shoots next.</summary>
        public int Next { get; private set; }

        /// <summary>0..1: it is being used — shot with, dug with, scanned with.</summary>
        public float Used => Math.Max(_forward, _work);

        /// <summary>0..1: the weapon has moved forward.</summary>
        public float Forward => Ease(_forward);

        /// <summary>Whether its tool works right now.</summary>
        public bool Working => _workLeft > 0f;

        /// <summary>The middle of the pattern, from the place where it hangs: a slow bob that stops while the tool works.</summary>
        public Vector3 Middle => _calm ? Vector3.Zero : new Vector3(0f, Bob * (1f - _work) * (float)Math.Sin(_time * 1.7), 0f);

        /// <summary>The next stone shot. True when this was a new press, false for a further shot of the same one.</summary>
        public bool Fire()
        {
            if (!Pattern.Shoots)
            {
                return false;
            }

            bool press = _sinceShot > SamePress;
            _sinceFired[Next] = 0f;
            _sinceShot = 0f;
            Next = (Next + 1) % _sinceFired.Length;
            if (Pattern.Kind == HeldFloatProperties.Ring)
            {
                // A ring that is not drawn does not turn: it owes one step at most, or it would whirl when it is seen again.
                float step = 360f / _sinceFired.Length;
                _owed += _owed < step ? step : 0f;
            }

            return press;
        }

        /// <summary>The tool works for the next <paramref name="seconds"/>; asked again while it goes on.</summary>
        public void Work(float seconds)
        {
            if (!Pattern.Shoots)
            {
                _workLeft = Math.Max(_workLeft, seconds);
            }
        }

        /// <summary>One frame.</summary>
        public void Step(float dt, bool calm)
        {
            dt = Math.Max(0f, Math.Min(0.1f, dt));
            _calm = calm;
            _workLeft = Math.Max(0f, _workLeft - dt);
            _sinceShot = Math.Min(Spent, _sinceShot + dt);
            for (int i = 0; i < _sinceFired.Length; i++)
            {
                _sinceFired[i] = Math.Min(Spent, _sinceFired[i] + dt);
            }

            bool forward = _sinceShot < ForwardHold;
            if (calm)
            {
                _forward = _owed = 0f;
                _work = Working ? 1f : 0f;
                return;
            }

            _time = (_time + dt) % 3600f;
            _forward = Towards(_forward, forward ? 1f : 0f, dt / (forward ? ForwardIn : ForwardOut));
            _work = Towards(_work, Working ? 1f : 0f, dt / (Working ? WorkIn : WorkOut));
            float turned = Math.Min(_owed, dt / RingTurn * 360f / _sinceFired.Length);
            _owed -= turned;
            if (Pattern.Kind == HeldFloatProperties.Ring)
            {
                _turn = Wrap(_turn + turned + (RingDrift * (1f - _forward) * dt)); // it holds still while it shoots
            }

            _flow = Wrap(_flow + (PumpSpeed * _work * dt));
            for (int g = 0; g < _groupTurn.Length && _groupTurn.Length > 1; g++)
            {
                float speed = ConeIdle + ((ConeSpeed - ConeIdle) * _work);
                _groupTurn[g] = Wrap(_groupTurn[g] + ((g % 2 == 0 ? speed : -speed) * dt)); // ring against ring
            }
        }

        /// <summary>Stone <paramref name="stone"/> this frame. <paramref name="gathered"/>: 1 = together, 0 = flown apart and gone.</summary>
        public FloatPose Pose(int stone, float gathered)
        {
            var s = Pattern.Stones[stone];
            var at = s.At;
            float roll = s.Roll;
            if (!_calm)
            {
                Move(stone, s, ref at, ref roll);
            }

            float g = Math.Max(0f, Math.Min(1f, gathered));
            if (g < 1f)
            {
                at = (at * (1f + (1.2f * (1f - g)))) + (Apart(stone) * (Pattern.Radius * 0.9f * (1f - g)));
                roll += 140f * (1f - g);
            }

            return new FloatPose(at, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, roll * (float)Math.PI / 180f), g, Glow(stone));
        }

        /// <summary>Where an effect leaves the pattern: the front of the stone that shoots next, a drill's tip, the eye, the pump's mouth.
        /// From the middle of the pattern, like <see cref="Pose"/>.</summary>
        public Vector3 Muzzle()
        {
            if (!Pattern.Shoots)
            {
                return new Vector3(0f, 0f, Pattern.Nose);
            }

            var at = Pose(Next, 1f).At;
            return new Vector3(at.X, at.Y, at.Z + (Pattern.Stones[Next].Size.Z * 0.5f));
        }

        /// <summary>How bright stone <paramref name="stone"/> is, as a step of <see cref="GlowLevels"/>.</summary>
        public int Glow(int stone)
        {
            if (!Pattern.Shoots)
            {
                return Working ? GlowLevels - 1 : 1;
            }

            float back = _sinceFired[stone] / Math.Max(0.05f, Pause);
            return back < 0.5f ? 0 : back < 1f ? 1 : stone == Next ? GlowLevels - 1 : 2;
        }

        private void Move(int stone, in FloatStone s, ref Vector3 at, ref float roll)
        {
            switch (Pattern.Kind)
            {
                case HeldFloatProperties.Ring:
                    Turn(_turn, ref at, ref roll);
                    at.Z -= Kick(stone);
                    break;
                case HeldFloatProperties.Triangle:
                    at *= 1f + (0.02f * (float)Math.Sin((_time * 1.1) + (stone * 2.1)));
                    at.Z -= Kick(stone);
                    break;
                case HeldFloatProperties.Cone:
                    Turn(_groupTurn[s.Group], ref at, ref roll);
                    break;
                case HeldFloatProperties.Eye when stone > 0:
                    at.Y *= 0.62f + (0.38f * Ease(_work)); // the lids: half open, wide open while it looks
                    break;
                case HeldFloatProperties.Pump:
                    Turn(_flow, ref at, ref roll);
                    at.Z += 0.45f * Pattern.Radius * _work * (float)Math.Sin((_time * 7.0) + (stone * 1.05));
                    break;
                case HeldFloatProperties.Orbit:
                    double a = _time * Math.PI / 6.0;
                    float c = (float)Math.Cos(a), n = (float)Math.Sin(a);
                    at = new Vector3((at.X * c) + (at.Z * n), at.Y, (at.Z * c) - (at.X * n));
                    break;
            }
        }

        private float Kick(int stone)
        {
            float t = _sinceFired[stone] / KickSeconds;
            return t >= 1f ? 0f : KickBack * (float)Math.Sin(Math.Sqrt(t) * Math.PI); // back at once, home slowly
        }

        /// <summary>Counter-clockwise about the forward axis for whoever holds it: the next stone comes up to the last one's place.</summary>
        private static void Turn(float degrees, ref Vector3 at, ref float roll)
        {
            double a = degrees * Math.PI / 180.0;
            float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
            at = new Vector3((at.X * c) - (at.Y * s), (at.X * s) + (at.Y * c), at.Z);
            roll += degrees;
        }

        /// <summary>A direction of its own for every stone to fly in from.</summary>
        private static Vector3 Apart(int stone)
        {
            double a = stone * 2.399963; // the golden angle: neighbours never fly together
            return new Vector3((float)Math.Cos(a), (float)Math.Sin(a), ((stone * 0.37f) % 1f) - 0.5f);
        }

        private static float Towards(float from, float to, float step)
            => from < to ? Math.Min(to, from + step) : Math.Max(to, from - step);

        private static float Wrap(float degrees) => degrees >= 360f ? degrees - 360f : degrees < 0f ? degrees + 360f : degrees;

        private static float Ease(float t) => t * t * (3f - (2f * t));
    }
}
