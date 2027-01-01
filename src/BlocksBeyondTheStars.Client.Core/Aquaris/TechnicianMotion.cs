// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Numerics;

namespace BlocksBeyondTheStars.Client.Aquaris
{
    /// <summary>Where one group of the technician is: moved and turned about its own pivot, and stretched there.</summary>
    public struct GroupPose
    {
        public Vector3 Offset;
        public Quaternion Turn;
        public Vector3 Scale;

        public static GroupPose Rest => new GroupPose { Offset = Vector3.Zero, Turn = Quaternion.Identity, Scale = Vector3.One };
    }

    /// <summary>
    /// How the living technician moves (#4924), without Unity: a slow bob of 3 cm, the halo turning ten degrees a second, the wings
    /// waving, a blink now and then. While it speaks its signs shine brighter and the halo beats outward; its mouth is its light. It
    /// looks at a player nearby with the eye first and turns the body after it. With Reduced effects only the eye and the body turn,
    /// slowly. With Reduce flashes the light never pulses and takes longer than <see cref="SlowestFlash"/> for any change.
    /// The five groups are rigid: each frame is five transforms and two numbers for the light.
    /// </summary>
    public sealed class TechnicianMotion
    {
        /// <summary>It looks at a player this close (metres).</summary>
        public const float LookRange = 7f;

        /// <summary>How bright the signs and the eye are while it is quiet (<c>_Glow</c>).</summary>
        public const float StoneGlow = 0.9f;

        public const float EyeGlow = 0.7f;

        /// <summary>No change of light is faster than this with Reduce flashes on (seconds for the whole way).</summary>
        public const float SlowestFlash = 0.3f;

        /// <summary>How far the eye turns in its ring, in degrees.</summary>
        public const float EyeYaw = 35f;

        public const float EyePitch = 20f;

        private const float TalkSeconds = 0.35f;
        private const float TalkBeat = 2.2f;      // beats a second: under the three a flash may have
        private const float SpinSeconds = 1.6f;
        private const float BlinkEvery = 5.3f;
        private const float BlinkSeconds = 0.36f;
        private const float BodyFollows = 18f;    // the body comes after the eye from this many degrees on
        private const float Degrees = MathF.PI / 180f;

        private double _clock;
        private float _speaks;
        private float _talk;
        private float _spin = -1f;
        private bool _placed;

        /// <summary>The way the body faces, in degrees as Unity turns about y.</summary>
        public float BodyYaw { get; private set; }

        /// <summary>The eye's turn against the body, in degrees: positive yaw to the right, positive pitch up.</summary>
        public float GazeYaw { get; private set; }

        public float GazePitch { get; private set; }

        /// <summary>How much it is speaking, 0..1.</summary>
        public float Talk => _talk;

        /// <summary>It speaks for <paramref name="seconds"/> from now on.</summary>
        public void Speak(float seconds) => _speaks = Math.Max(_speaks, seconds);

        /// <summary>It is happy: the halo runs once around.</summary>
        public void Spin()
        {
            if (_spin < 0f)
            {
                _spin = 0f;
            }
        }

        /// <summary>Starts again from the rest pose (the end of the waking scene), facing <paramref name="bodyYaw"/>.</summary>
        public void Restart(float bodyYaw)
        {
            _clock = 0;
            _speaks = 0f;
            _talk = 0f;
            _spin = -1f;
            GazeYaw = 0f;
            GazePitch = 0f;
            BodyYaw = bodyYaw;
            _placed = true;
        }

        /// <summary>One frame on. <paramref name="homeYaw"/> is the way the server lets it face; with
        /// <paramref name="sees"/> a player stands at <paramref name="toPlayer"/> as seen from the eye (world axes).</summary>
        public void Step(float dt, float homeYaw, bool sees, Vector3 toPlayer, bool calm)
        {
            dt = Math.Min(Math.Max(dt, 0f), 0.1f);
            if (!_placed)
            {
                BodyYaw = homeYaw;
                _placed = true;
            }

            float flat = MathF.Sqrt((toPlayer.X * toPlayer.X) + (toPlayer.Z * toPlayer.Z));
            sees &= flat > 0.05f || Math.Abs(toPlayer.Y) > 0.05f;
            float pace = calm ? 0.5f : 1f;
            float aim = sees && flat > 0.05f ? MathF.Atan2(toPlayer.X, toPlayer.Z) / Degrees : sees ? BodyYaw : homeYaw;
            float off = Wrap(aim - BodyYaw);
            float slack = sees ? BodyFollows : 0f;
            float body = Math.Sign(off) * Math.Max(0f, Math.Abs(off) - slack);
            // It sets off and arrives gently: the last degrees are slow.
            BodyYaw = Wrap(BodyYaw + Limit(body, Math.Min(70f, (Math.Abs(body) * 2.5f) + 2f) * pace * dt));

            float yaw = sees ? Clamp(Wrap(aim - BodyYaw), EyeYaw) : 0f;
            float pitch = sees ? Clamp(MathF.Atan2(toPlayer.Y, Math.Max(flat, 0.05f)) / Degrees, EyePitch) : 0f;
            GazeYaw += Limit(yaw - GazeYaw, 110f * pace * dt);
            GazePitch += Limit(pitch - GazePitch, 70f * pace * dt);

            _talk += Limit((_speaks > 0f ? 1f : 0f) - _talk, dt / TalkSeconds);
            _speaks = Math.Max(0f, _speaks - dt);
            if (calm)
            {
                _spin = -1f;
                return; // the clock stands: nothing floats about
            }

            _clock += dt;
            if (_spin >= 0f)
            {
                _spin += dt / SpinSeconds;
                _spin = _spin >= 1f ? -1f : _spin;
            }
        }

        /// <summary>The pose of <paramref name="group"/> now. With <paramref name="calm"/> only the gaze is left.</summary>
        public GroupPose Pose(TechnicianGroup group, bool calm)
        {
            var pose = GroupPose.Rest;
            if (group == TechnicianGroup.Eye)
            {
                // Unity's turn about x is positive downward.
                pose.Turn = Quaternion.CreateFromYawPitchRoll(GazeYaw * Degrees, -GazePitch * Degrees, 0f);
            }

            if (calm)
            {
                return pose;
            }

            pose.Offset.Y = 0.03f * Wave(0.22);
            switch (group)
            {
                case TechnicianGroup.Eye:
                    pose.Scale = new Vector3(1f, 1f - (0.86f * Blink()), 1f);
                    break;
                case TechnicianGroup.Collar:
                    pose.Turn = Roll(2.5f * Wave(0.13));
                    break;
                case TechnicianGroup.Halo:
                    float spin = _spin < 0f ? 0f : _spin * _spin * (3f - (2f * _spin));
                    pose.Turn = Roll((float)((_clock * 10.0) % 360.0) + (360f * spin));
                    pose.Scale = new Vector3(1f + (0.05f * _talk * Beat()), 1f + (0.05f * _talk * Beat()), 1f);
                    break;
                default:
                    float side = group == TechnicianGroup.WingLeft ? -1f : 1f;
                    float lift = 6f * Wave(0.27);
                    pose.Turn = Quaternion.CreateFromYawPitchRoll(side * 5f * Wave(0.27) * Degrees, 0f, side * (lift + (4f * _talk * Beat())) * Degrees);
                    break;
            }

            return pose;
        }

        /// <summary>The light of the signs now (<c>_Glow</c>); <paramref name="steady"/>: Reduced effects or Reduce flashes.</summary>
        public float StoneLight(bool steady) => StoneGlow + (_talk * (0.45f + (steady ? 0f : 0.35f * Beat())));

        /// <summary>The light of the eye now.</summary>
        public float EyeLight(bool steady) => EyeGlow + (_talk * (0.20f + (steady ? 0f : 0.15f * Beat())));

        /// <summary>A sine of <paramref name="hertz"/> that is 0 when the clock starts.</summary>
        private float Wave(double hertz) => (float)Math.Sin(_clock * hertz * Math.PI * 2.0);

        private float Beat() => 0.5f - (0.5f * (float)Math.Cos(_clock * TalkBeat * Math.PI * 2.0));

        private float Blink()
        {
            double at = _clock % BlinkEvery;
            return at < BlinkEvery - BlinkSeconds ? 0f : (float)Math.Sin((at - (BlinkEvery - BlinkSeconds)) / BlinkSeconds * Math.PI);
        }

        private static Quaternion Roll(float degrees) => Quaternion.CreateFromAxisAngle(Vector3.UnitZ, degrees * Degrees);

        private static float Limit(float way, float most) => Math.Max(-most, Math.Min(most, way));

        private static float Clamp(float value, float most) => Limit(value, most);

        private static float Wrap(float degrees)
        {
            float d = degrees % 360f;
            return d > 180f ? d - 360f : d < -180f ? d + 360f : d;
        }
    }
}
