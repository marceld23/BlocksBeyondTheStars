// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// One finger followed by an on-screen touch control (#4490, #4491). uGUI hands out no drag events while the cursor
    /// is locked (<c>PointerInputModule.ProcessDrag</c> returns early on <c>CursorLockMode.Locked</c>, for touches too),
    /// and play locks it every frame — so the look area and the move stick could not rely on <c>OnDrag</c>. A control now
    /// keeps the finger it was pressed with and reads that finger's position every frame; this class is the bookkeeping:
    /// the press point, whether the finger has moved past the tap threshold (from then on it is a drag, and its release no
    /// tap), and the movement to hand on since the last frame — nothing before the threshold, every pixel after it, like
    /// uGUI's own drag.
    /// </summary>
    public sealed class TouchFingerTrack
    {
        /// <summary>#4491: how many tap thresholds a finger that pressed an on-screen BUTTON must travel before it turns
        /// the view. The tap threshold is about a millimetre; a thumb that holds MINE or JUMP drifts that much without
        /// meaning to steer, so only a deliberate swipe from a button turns the view.</summary>
        public const float ButtonLookThresholdScale = 4f;

        private float _pressX, _pressY, _lastX, _lastY;

        /// <summary>The followed finger's id, or −1 while none is.</summary>
        public int FingerId { get; private set; } = -1;

        /// <summary>A finger is being followed.</summary>
        public bool Active => FingerId >= 0;

        /// <summary>The followed finger has moved past the tap threshold since it was pressed.</summary>
        public bool Dragging { get; private set; }

        /// <summary>Starts following <paramref name="fingerId"/>, pressed at (<paramref name="x"/>, <paramref name="y"/>)
        /// in screen pixels. A negative id (a mouse pointer) follows nothing.</summary>
        public void Begin(int fingerId, float x, float y)
        {
            FingerId = fingerId < 0 ? -1 : fingerId;
            Dragging = false;
            _pressX = _lastX = x;
            _pressY = _lastY = y;
        }

        /// <summary>The followed finger is at (<paramref name="x"/>, <paramref name="y"/>) this frame: the movement since
        /// the last frame to hand on — zero until the finger is farther than <paramref name="threshold"/> pixels from where
        /// it was pressed, then all of it.</summary>
        public (float X, float Y) Step(float x, float y, float threshold)
        {
            if (!Active)
            {
                return (0f, 0f);
            }

            float dx = x - _lastX;
            float dy = y - _lastY;
            _lastX = x;
            _lastY = y;
            if (!Dragging)
            {
                float ox = x - _pressX;
                float oy = y - _pressY;
                if ((ox * ox) + (oy * oy) <= threshold * threshold)
                {
                    return (0f, 0f);
                }

                Dragging = true;
            }

            return (dx, dy);
        }

        /// <summary>Stops following. <see cref="Dragging"/> keeps its answer until the next <see cref="Begin"/>, so the
        /// release can still ask whether it ended a drag or a tap.</summary>
        public void End() => FingerId = -1;
    }
}
