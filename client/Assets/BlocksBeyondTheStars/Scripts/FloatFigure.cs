// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.Floating;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// A floating item on one figure (#4928): which of the places of <see cref="FloatPlaces"/> its stones hang at, how they get from one
    /// to the next, and how far the arm points while they are used. Empty for everybody who holds something else.
    /// </summary>
    public sealed class FloatFigure
    {
        private const float AskWallEvery = 0.25f, ReachIn = 9f, ReachOut = 4f, WallMargin = 0.2f;
        private static readonly Vector3 Head = new Vector3(0f, 1.6f, 0f);

        private bool _placed, _narrow, _still;
        private float _askIn, _scale;
        private Vector3 _at;
        private FloatBody _body;

        /// <summary>The stones, or null while the figure holds something else.</summary>
        public FloatStones Stones { get; private set; }

        /// <summary>The own figure is seen over its right shoulder: the stones hang at the left.</summary>
        public bool OverShoulder { get; set; }

        /// <summary>0..1: the arm points the way.</summary>
        public float Reach { get; private set; }

        /// <summary>A new item is held.</summary>
        public void Take(GameObject held)
        {
            Stones = held != null && held.TryGetComponent(out FloatStones stones) ? stones : null;
            _placed = false;
            _askIn = 0f;
            Reach = 0f;
        }

        /// <summary>The right arm while the stones are used: straight at what the figure looks at, with an empty hand.</summary>
        public void PoseArm(float dt, float look, ref float arm, ref float elbow)
        {
            if (Stones == null)
            {
                return;
            }

            bool used = Stones.Motion.Used > 0.01f;
            Reach = Mathf.MoveTowards(Reach, used ? 1f : 0f, dt * (used ? ReachIn : ReachOut));
            float k = Mathf.SmoothStep(0f, 1f, Reach);
            arm = Mathf.Lerp(arm, Mathf.Clamp(-85f + look, -150f, -25f), k);
            elbow = Mathf.Lerp(elbow, -6f, k);
        }

        /// <summary>One frame, after the body has its pose. <paramref name="look"/>: degrees the figure looks down.</summary>
        public void Pose(float dt, Transform figure, FloatBody body, float gathered, float look)
        {
            if (Stones == null)
            {
                return;
            }

            Stones.transform.localRotation = Quaternion.identity; // the poses turn what a hand holds; this hangs on the figure
            var eye = Camera.main;
            float far = eye != null ? (eye.transform.position - figure.position).sqrMagnitude : 0f;
            bool distant = far > FloatPlaces.StillBeyond * FloatPlaces.StillBeyond;
            bool still = _placed && gathered >= 1f && body == _body && distant;
            if (still && _still)
            {
                return; // they are children of the figure and go where it goes
            }

            _still = still;
            _body = body;
            AskWall(dt, figure, far);
            var wanted = FloatPlaces.OnFigure(body, OverShoulder, _narrow);
            float scale = wanted?.Scale ?? 0f;
            var at = wanted is { } p ? GlyphStones.ToUnity(p.At) : _at;
            if (!_placed || distant || UiKit.ReducedMotion || FxKit.ReducedEffects)
            {
                (_at, _scale) = (at, scale);
            }
            else
            {
                _at = Vector3.MoveTowards(_at, at, FloatPlaces.FigureSpeed * dt);
                _scale = Mathf.MoveTowards(_scale, scale, FloatPlaces.FigureSpeed * dt);
            }

            _placed = true;
            Stones.Drive(dt, gathered, figure, _at, Quaternion.Euler(Mathf.Clamp(look, -60f, 60f), 0f, 0f), _scale);
        }

        /// <summary>Four times a second and only near the camera: is a wall where the stones want to be?</summary>
        private void AskWall(float dt, Transform figure, float far)
        {
            _askIn -= dt;
            if (_askIn > 0f || far > FloatPlaces.StillBeyond * FloatPlaces.StillBeyond)
            {
                return;
            }

            _askIn = AskWallEvery;
            var from = figure.TransformPoint(Head);
            var to = figure.TransformPoint(GlyphStones.ToUnity(FloatPlaces.Wanted(OverShoulder))) - from;
            _narrow = Physics.Raycast(from, to, to.magnitude + WallMargin, Physics.DefaultRaycastLayers & PlayerController.WorldRayMask, QueryTriggerInteraction.Ignore);
        }
    }
}
