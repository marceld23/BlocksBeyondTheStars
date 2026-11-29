// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.Feel;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// #4107: a villager looks up at a firework — the head tips back and the free (left) hand comes up to shade the eyes,
    /// held for the time the server holds the NPC, eased in and out. Rides on the timed emotes (<c>PoseFeel</c>): it plays
    /// only while the figure stands free, and a lying, climbing or seated figure never looks up.
    /// </summary>
    public sealed partial class PlayerAvatar
    {
        /// <summary>How far the head tips back, in degrees.</summary>
        private const float LookUpTilt = 38f;

        private float _lookUpTimer;
        private float _lookUpSeconds = 4f;

        /// <summary>Looks up at the sky for <paramref name="seconds"/>, one hand shading the eyes. Ignored while lying.</summary>
        public void LookUp(float seconds)
        {
            if (_lying)
            {
                return;
            }

            _lookUpSeconds = Mathf.Max(0.5f, seconds);
            _lookUpTimer = _lookUpSeconds;
        }

        /// <summary>The look-up on top of the pose: the head back, the left arm raised and bent to the brow.</summary>
        private void PoseLookUp(float dt, ref float armL, ref float elbowL, ref float rollL, ref float nod)
        {
            if (_lookUpTimer <= 0f)
            {
                return;
            }

            _lookUpTimer -= dt;
            float k = EmoteCurves.Envelope(1f - Mathf.Clamp01(_lookUpTimer / _lookUpSeconds), 0.12f, 0.18f);
            nod -= LookUpTilt * k;
            armL = Mathf.Lerp(armL, -128f, k);
            elbowL = Mathf.Lerp(elbowL, -104f, k);
            rollL = Mathf.Lerp(rollL, 14f, k);
        }
    }
}
