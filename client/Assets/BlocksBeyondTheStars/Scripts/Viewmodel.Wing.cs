// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>What the first-person view of the rocket hang glider (<see cref="FirstPersonWing"/>, #4919) asks of the hands:
    /// whether they show, whether the left one is free for the bar, and the size they have at this field of view.</summary>
    public sealed partial class Viewmodel
    {
        /// <summary>The player's own hands are in the picture: on foot, in first person, outside any film or capture run.</summary>
        internal bool HandsShown => _visible && !_eva && !_hiddenForSpace && !_hiddenForCapture;

        /// <summary>The left hand holds nothing of its own (a fight glove, a wall, a carried block). A rifle's left hand lets go as the
        /// wing opens (<see cref="PlayerAvatar.LeftHandBusy"/>); only then is it on the bar, so there are never two.</summary>
        internal bool LeftHandFree => _climbBlend <= 0f && _carryView <= 0f && _kind != HeldItem.Kind.Gloves && !_hands.LeftOnGun;

        /// <summary>A left suit hand for the wing's bar, its fist at the end of a forearm that runs out of the picture.</summary>
        internal Transform BuildBarHand()
        {
            var arm = HeldItem.BuildCarryArm(transform, HeldItem.For(null, null).tint, left: true);
            ShowSuitColour(arm);
            return arm.transform;
        }

        /// <summary>Puts a part into the picture at <paramref name="at"/> (metres at the reference field of view), so that it keeps
        /// its place and its size on the screen whatever the player's field of view is.</summary>
        internal void PlaceInView(Transform part, Vector3 at, Vector3 size)
        {
            part.localPosition = Compensated(at);
            part.localScale = size * _fovScale;
        }

        /// <summary>The held items' size, which the hand on the bar shares.</summary>
        internal const float HandScale = ItemScale;
    }
}
