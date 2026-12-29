// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// #4107: a villager looks up at a firework — the head tips back and the free (left) hand comes up to shade the eyes,
    /// held for the time the server holds the NPC, eased in and out. The head's part is <see cref="AvatarHead"/>'s, so it plays on a
    /// chair and in a train as well (#4779); a sleeping, climbing or defeated figure never looks up.
    /// </summary>
    public sealed partial class PlayerAvatar
    {
        /// <summary>Looks up at the sky for <paramref name="seconds"/>, one hand shading the eyes. Ignored while lying.</summary>
        public void LookUp(float seconds)
        {
            if (!_lying)
            {
                _headPose.LookUp(seconds);
            }
        }

        /// <summary>#4779: the head is tipped back to the sky; whoever steers the look has nobody to look at meanwhile.</summary>
        public bool LooksUp => _headPose.LooksUp;

        /// <summary>The look-up on top of the pose: the left arm raised and bent to the brow.</summary>
        private void PoseLookUp(ref float armL, ref float elbowL, ref float rollL)
        {
            float k = _headPose.LookUpShare;
            if (k <= 0f)
            {
                return;
            }

            armL = Mathf.Lerp(armL, -141f, k); // the brow goes back with the neck (#4776), and the hand with it
            elbowL = Mathf.Lerp(elbowL, -104f, k);
            rollL = Mathf.Lerp(rollL, 14f, k);
        }
    }
}
