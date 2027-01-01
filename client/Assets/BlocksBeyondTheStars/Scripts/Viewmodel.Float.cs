// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.Floating;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>A floating item in first person (#4928), on a spacewalk too: a weapon hangs as an open frame round the crosshair, a tool low at
    /// the right. No hand and no swing; an item switch flies the stones together, or apart.</summary>
    public sealed partial class Viewmodel
    {
        private bool Floats(out FloatStones stones)
        {
            stones = null;
            return _kind == HeldItem.Kind.Float && _mesh != null && _mesh.TryGetComponent(out stones);
        }

        /// <summary>The next stone shoots (ask <see cref="TryMuzzle"/> first, it says where this shot starts); it stays dark for
        /// <paramref name="pause"/> seconds.</summary>
        public void FloatShot(float pause)
        {
            FinishSwap();
            if (Floats(out var stones))
            {
                stones.Fire(pause);
            }
        }

        /// <summary>A tool made of stones works for a moment; nothing for every other item.</summary>
        public void FloatWork(float seconds)
        {
            if (Floats(out var stones))
            {
                stones.Work(seconds);
            }
        }

        /// <summary>The swing of an item that floats. False for every other item.</summary>
        private bool FloatSwing()
        {
            if (!Floats(out var stones))
            {
                return false;
            }

            stones.Swing();
            return true;
        }

        /// <summary>The stones' frame in place of the held item's pose. False for every other item.</summary>
        private bool PoseFloat(float dt)
        {
            if (!Floats(out var stones))
            {
                return false;
            }

            PoseCarry(shown: false);
            var pattern = stones.Motion.Pattern;
            var place = FloatPlaces.InView(pattern, stones.Motion.Forward);
            var at = Compensated(GlyphStones.ToUnity(place.At));
            place = new FloatPlace(new System.Numerics.Vector3(at.x, at.y, at.z), place.Scale * _fovScale, place.Pitch, place.Yaw);
            float share = BeforeWall(pattern, place);
            float climb = Mathf.SmoothStep(0f, 1f, _climbBlend * 2f); // the hands are needed on the wall: the stones fly apart
            stones.Drive(dt, (1f - _swap.Drop) * (1f - climb), transform, at * share, Quaternion.Euler(place.Pitch, place.Yaw, 0f), place.Scale * share);
            return true;
        }

        /// <summary>How much the picture is drawn toward the eye so that no stone sticks in a wall.</summary>
        private float BeforeWall(FloatPattern pattern, FloatPlace place)
        {
            float share = 1f;
            for (int probe = 0; probe < FloatPlaces.Probes; probe++)
            {
                var to = GlyphStones.ToUnity(FloatPlaces.ProbeEnd(pattern, place, probe));
                float length = to.magnitude;
                if (Physics.Raycast(transform.position, transform.TransformDirection(to), out var hit, length, Physics.DefaultRaycastLayers & PlayerController.WorldRayMask,
                        QueryTriggerInteraction.Ignore))
                {
                    share = Mathf.Min(share, FloatPlaces.ShareBefore(hit.distance, length));
                }
            }

            return share;
        }
    }
}
