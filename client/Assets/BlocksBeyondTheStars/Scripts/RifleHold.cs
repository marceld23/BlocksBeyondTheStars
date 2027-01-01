// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// How a figure holds its item in third person: the stance with the tip it is carried at (#3763), a drill held steady
    /// (<see cref="Drill"/>), and a rifle in both hands (#4920). A rifle is carried low across the body; a shot brings it to the
    /// shoulder for a few seconds, where it follows the look, and kicks both arms instead of the chop every other tool makes.
    /// <para>The gun has its place in front of the body and both arms follow it (<see cref="RiflePose"/>), after everything else has
    /// set its joint angles. When the hands are needed for something else the pose eases out, and the figure holds the rifle in one
    /// hand, level, like a pistol.</para>
    /// </summary>
    public sealed class RifleHold
    {
        private const float AimUpPerSecond = 12f, AimDownPerSecond = 3f, LookPerSecond = 12f;

        /// <summary>The stance of the item in the hand.</summary>
        public HeldStance Stance { get; private set; }

        /// <summary>Degrees the carried item tips up from level in the hand.</summary>
        public float Tip { get; private set; }

        /// <summary>0..1: a drill with a bit is held steady ahead.</summary>
        public float Drill { get; set; }

        /// <summary>A rifle is in the hands.</summary>
        public bool Rifle => Stance == HeldStance.Rifle;

        /// <summary>Degrees the muzzle is up from the last shot's kick.</summary>
        public float KickLift => RiflePose.FigureKickLift * Kick;

        private float Kick => _kick <= 0f ? 0f : Mathf.Sin(Mathf.Clamp01(1f - (_kick / RiflePose.FigureKickSeconds)) * Mathf.PI);

        private System.Numerics.Vector3 _foreEnd, _magazine, _butt;
        private float _both;  // 0 = one hand … 1 = both
        private float _aim;   // 0 = carried low … 1 = at the shoulder
        private float _aimed; // seconds it stays there
        private float _kick;  // seconds left of the kick
        private float _look;

        /// <summary>A new item comes into the hand.</summary>
        public void Take(HeldItem.Kind kind, string itemKey)
        {
            Stance = HeldStances.For(kind.ToString(), HeldItem.StanceOf(itemKey));
            Tip = HeldStances.CarryTip(Stance);
            Drill = _both = _aim = _aimed = _kick = 0f;
            if (Rifle)
            {
                var parts = RifleHands.PartsOf(itemKey);
                _foreEnd = RiflePose.ForeEnd(parts, RiflePose.FigureHold);
                _magazine = RiflePose.Magazine(parts);
                _butt = RiflePose.Butt(parts);
            }
        }

        /// <summary>A shot, or a tick of a held beam: the rifle comes up and kicks. False for every other item.</summary>
        public bool Fire()
        {
            if (!Rifle)
            {
                return false;
            }

            _aimed = RiflePose.AimSeconds;
            _kick = RiflePose.FigureKickSeconds;
            return true;
        }

        /// <summary>Puts both arms on the rifle, over the pose underneath. <paramref name="free"/>: the figure has both hands for it;
        /// <paramref name="share"/> 0..1 fades the whole hold (a hand on its way to the hip); <paramref name="look"/> degrees,
        /// positive = down; <paramref name="reload"/> moves the left hand to the magazine.</summary>
        public void Pose(float dt, bool free, float share, float look, HeldFlourishPose reload, Transform armL, Transform elbowL,
            Transform armR, Transform elbowR, Transform gun)
        {
            if (!Rifle || gun == null || elbowL == null || elbowR == null)
            {
                return;
            }

            _aimed -= dt;
            _kick -= dt;
            _look = Mathf.Lerp(_look, look, 1f - Mathf.Exp(-dt * LookPerSecond));
            _aim = Mathf.MoveTowards(_aim, _aimed > 0f ? 1f : 0f, dt * (_aimed > 0f ? AimUpPerSecond : AimDownPerSecond));
            _both = Mathf.MoveTowards(_both, free ? 1f : 0f, dt / RiflePose.LetGoSeconds);
            float k = Mathf.SmoothStep(0f, 1f, _both) * share;
            if (k <= 0f)
            {
                return;
            }

            var hold = RiflePose.Figure(_butt, _aim, _look, Kick);
            var right = RiflePose.RightArm(hold);
            var leftHand = System.Numerics.Vector3.Lerp(_foreEnd, _magazine, reload.OffHand)
                - new System.Numerics.Vector3(0f, RiflePose.ReloadPull * reload.OffHandPull, 0f);
            var left = RiflePose.LeftArm(hold, leftHand);
            Turn(armR, Of(right.Shoulder), k);
            Turn(elbowR, Quaternion.Euler(right.Elbow, 0f, 0f), k);
            Turn(armL, Of(left.Shoulder), k);
            Turn(elbowL, Quaternion.Euler(left.Elbow, 0f, 0f), k);
            Turn(gun, Quaternion.Inverse(Of(RiflePose.Forearm(right))) * Of(hold.Turn), k);
        }

        private static void Turn(Transform joint, Quaternion to, float k)
            => joint.localRotation = k >= 1f ? to : Quaternion.Slerp(joint.localRotation, to, k);

        private static Quaternion Of(System.Numerics.Quaternion q) => new Quaternion(q.X, q.Y, q.Z, q.W);
    }
}
