// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The climbing figure (#2193). The legs, the slide and the pull-up are joint angles like the walk's
    /// (<see cref="PoseClimb"/>); the arms of the climb itself reach for places on the wall (<see cref="PlaceClimbArms"/>), so the
    /// hands never sink into it.
    /// </summary>
    public sealed partial class PlayerAvatar
    {
        private const float ClimbArm = -140f, ClimbElbow = -30f; // a raised arm: what a swing on the wall starts from

        /// <summary>
        /// The climb poses (#2193), in the same joint angles as the walk (negative shoulder/hip = forward and up):
        /// <list type="bullet">
        /// <item><b>Climb</b> — hand over hand: the arms reach up in turn (<see cref="PlaceClimbArms"/>) while the opposite knee
        /// comes up and pushes, the rhythm following the climb (vertical plus sideways speed).</item>
        /// <item><b>Hang</b> — both hands high on the wall, knees a little bent, a slow breath in the arms.</item>
        /// <item><b>Strain</b> — the limbs shake and the reach shortens as the grip tires.</item>
        /// <item><b>Slide</b> — arms straight up, legs straight, a jitter from the scraping wall.</item>
        /// <item><b>Pull-up</b> — the arms press down on the edge while one knee swings up over it.</item>
        /// </list>
        /// </summary>
        private void PoseClimb(float dt, float vy, float speed,
            out float armL, out float armR, out float elbowL, out float elbowR,
            out float legL, out float legR, out float kneeL, out float kneeR)
        {
            if (_climbPullUp)
            {
                armL = armR = -55f;
                elbowL = elbowR = -75f;
                legL = -95f;
                kneeL = 100f;
                legR = -15f;
                kneeR = 25f;
                return;
            }

            if (_climbSliding)
            {
                float jitter = Mathf.Sin(Time.time * 41f) * 3f;
                armL = -168f + jitter;
                armR = -168f - jitter;
                elbowL = elbowR = -6f;
                legL = legR = -6f;
                kneeL = kneeR = 12f;
                return;
            }

            float travel = Mathf.Abs(vy) + speed; // vertical and sideways both move the hands
            float active = Mathf.Clamp01(travel / 1.2f);
            float phase = _climbRhythm.Phase + (dt * travel * 3.2f);
            float s = Mathf.Sin(phase);
            _climbRhythm = (phase, s, active);
            armL = armR = ClimbArm;
            elbowL = elbowR = ClimbElbow;

            // The knee opposite the reaching hand comes up and pushes.
            legL = -22f + (s * 30f * active);
            legR = -22f - (s * 30f * active);
            kneeL = 35f + (Mathf.Max(0f, -s) * 45f * active);
            kneeR = 35f + (Mathf.Max(0f, s) * 45f * active);

            if (_climbStrain > 0.01f)
            {
                float shake = _climbStrain * 4f;
                legL += Mathf.Sin((Time.time * 29f) + 2f) * shake * 0.6f;
                legR += Mathf.Sin((Time.time * 31f) + 3f) * shake * 0.6f;
            }
        }

        /// <summary>
        /// The arms of a climbing or hanging figure, after everything else set its joint angles: each hand has its place right in
        /// front of the wall and takes turns reaching up, and <see cref="ClimbFigurePose"/> bends the arm to it. A gesture or a blow
        /// keeps the arms it uses. The held item points up along the wall instead of into it.
        /// </summary>
        private void PlaceClimbArms()
        {
            if (!_climbing || _climbSliding || _climbPullUp || _roped || _cheerTimer > 0f || _punchTimer > 0f || _bowRaise > 0f
                || _elbowL == null || _elbowR == null)
            {
                return;
            }

            var (_, lift, active) = _climbRhythm;
            float breath = Mathf.Sin(Time.time * 1.4f) * 0.012f * (1f - active);
            float shake = _climbStrain * 0.02f;
            bool waving = _waveTimer > 0f;
            if (!waving || !_waveLeft)
            {
                var left = ClimbFigurePose.At(-1f, lift, active, _climbStrain, breath + (Mathf.Sin(Time.time * 33f) * shake));
                _armL.localRotation = Turned(left.Shoulder);
                _elbowL.localRotation = Quaternion.Euler(left.Elbow, 0f, 0f);
            }

            if (_swingTimer > 0f || (waving && !_waveLeft))
            {
                return; // the right hand uses its tool on the wall, or waves
            }

            var right = ClimbFigurePose.At(1f, -lift, active, _climbStrain, -breath + (Mathf.Sin((Time.time * 37f) + 1f) * shake));
            _armR.localRotation = Turned(right.Shoulder);
            _elbowR.localRotation = Quaternion.Euler(right.Elbow, 0f, 0f);
            if (_held != null && !_fightGloves)
            {
                _held.transform.localRotation = Quaternion.Inverse(_armR.localRotation * _elbowR.localRotation) * Quaternion.Euler(-90f, 0f, 0f);
            }
        }

        private static Quaternion Turned(System.Numerics.Quaternion q) => new Quaternion(q.X, q.Y, q.Z, q.W);
    }
}
