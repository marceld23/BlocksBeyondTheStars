// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The parts of a figure's jumping boots that live longer than one change of clothes: the spring boots' coils (#2295) —
    /// squashed on a landing, stretched on a jump, easing back — and the grav boots' glowing sole (#4918). Owned by
    /// <see cref="PlayerAvatar"/>, which builds the boxes.
    /// </summary>
    internal sealed class AvatarBoots
    {
        private const float Squash = 0.45f, Reach = 1.4f;
        private const float Attack = 0.06f, Release = 0.25f;

        private Transform _left, _right;
        private float _age = Attack + Release; // settled
        private float _peak = 1f;

        /// <summary>The grav boots' sole, made with the first pair; the figure destroys it with its own materials.</summary>
        public Material Sole;

        /// <summary>Spring boots are worn: there is something to move.</summary>
        public bool Springs => _left != null;

        /// <summary>The coils of the worn spring boots, or null for both.</summary>
        public void SetSprings(Transform left, Transform right)
        {
            _left = left;
            _right = right;
        }

        /// <summary>A landing: to ~45 % height, easing back over ~0.25 s.</summary>
        public void Compress() => Start(Squash);

        /// <summary>A jump: to ~140 % height, easing back over ~0.25 s.</summary>
        public void Stretch() => Start(Reach);

        private void Start(float peak)
        {
            _peak = peak;
            _age = 0f;
        }

        public void Tick(float dt)
        {
            if (_left == null || _right == null || _age >= Attack + Release)
            {
                return;
            }

            _age = Mathf.Min(Attack + Release, _age + dt);
            float k = _age < Attack
                ? Mathf.Lerp(1f, _peak, Mathf.SmoothStep(0f, 1f, _age / Attack))
                : Mathf.Lerp(_peak, 1f, Mathf.SmoothStep(0f, 1f, (_age - Attack) / Release));
            var scale = new Vector3(1f, k, 1f);
            _left.localScale = scale;
            _right.localScale = scale;
        }
    }
}
