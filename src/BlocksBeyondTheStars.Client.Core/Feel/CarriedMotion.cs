// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Numerics;

namespace BlocksBeyondTheStars.Client.Feel
{
    /// <summary>
    /// The player's OWN movement between two frames, measured in the frame that carries them (#4132, player report
    /// 2026-12-02: "on a train ride the item in the hand moves as if you were running very fast"). The first-person
    /// viewmodel took its walk-bob speed from the camera's world position; a rider at rest in a wagon doing 25 blocks a
    /// second therefore bobbed at full swing, about 7 times a second instead of a walk's 2.
    /// <para>The caller hands in the position in the carrying frame's own coordinates (the wagon the body is parented to;
    /// the world when nothing carries it) and a serial that changes whenever that frame does. The step is the displacement
    /// since the last call — and zero on the first call and on the call after the frame changed: positions of two different
    /// frames are not comparable, and boarding or leaving must not show as one enormous stride.</para>
    /// Unity-free so the rule is covered by plain .NET tests; <c>Viewmodel</c> owns the bob.
    /// </summary>
    public struct CarriedMotion
    {
        private bool _has;
        private int _frame;
        private Vector3 _last;

        /// <summary>The displacement in the carrying frame since the last step (frame units), zero when there is nothing
        /// to compare with.</summary>
        public Vector3 Step(Vector3 positionInFrame, int frameSerial)
        {
            var step = _has && _frame == frameSerial ? positionInFrame - _last : Vector3.Zero;
            _has = true;
            _frame = frameSerial;
            _last = positionInFrame;
            return step;
        }

        /// <summary>Forgets the last position: the next step is zero.</summary>
        public void Reset() => _has = false;
    }
}
