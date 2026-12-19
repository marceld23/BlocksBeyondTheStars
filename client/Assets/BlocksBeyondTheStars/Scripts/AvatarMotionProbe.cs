// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// #4466: what a figure reads its walk from — its motion since the last frame, measured in the frame it rides in. Every
    /// figure aboard a train travels through the world with its wagon (the own body is parented to it, a remote player and an
    /// NPC passenger are placed through <c>wagon.TransformPoint</c>), so measured in the world a standing rider moved at the
    /// train's speed and ran on the spot ("in a train it looks as if you were running", a child's report of 2026-12-19).
    /// With a frame set the last sample is kept in the frame's local space, and the step is where the figure is now minus
    /// where that sample lies in the frame today — the motion relative to the wagon, in world axes and world units. On foot
    /// (no frame) it is the plain world step, as before.
    /// </summary>
    internal sealed class AvatarMotionProbe
    {
        private Transform _frame;
        private bool _framed;    // a frame was set: a destroyed wagon (Unity-null) must not read a local sample as a world one
        private Vector3 _last;   // the last sample: frame-local while framed, world otherwise
        private bool _hasLast;

        /// <summary>Sets the moving frame the figure rides in (a train wagon), or null on foot. A change forgets the last
        /// sample, so getting on or off is never one huge step.</summary>
        public void SetFrame(Transform frame)
        {
            if (ReferenceEquals(frame, _frame))
            {
                return;
            }

            _frame = frame;
            _framed = frame != null;
            _hasLast = false;
        }

        /// <summary>This frame's motion of the world point <paramref name="worldPos"/> relative to the frame it rides in
        /// (vertical part included). False, with a zero step, for the first sample after a start or a frame change.</summary>
        public bool TryStep(Vector3 worldPos, out Vector3 step)
        {
            if (_framed && _frame == null)
            {
                SetFrame(null); // the wagon was destroyed under the figure: start afresh in the world
            }

            bool had = _hasLast;
            step = had ? worldPos - (_framed ? _frame.TransformPoint(_last) : _last) : Vector3.zero;
            _last = _framed ? _frame.InverseTransformPoint(worldPos) : worldPos;
            _hasLast = true;
            return had;
        }
    }
}
