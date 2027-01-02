// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.Aquaris;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The Aquaris stone armour on the figure (#4930), style <c>GearLook.StyleAquaris</c> in all four slots: glyph plates that hover off the
    /// suit. It is no closed suit — the suit, its colours and its paintings show between the plates. Places, meshes and the breathing are
    /// <see cref="AquarisArmour"/>'s and <see cref="AquarisPlates"/>'; the figure only hangs them on its joints, as gear parts.
    /// </summary>
    public sealed partial class PlayerAvatar
    {
        private void BuildAquarisHelmet() => HangAquaris(ArmourJoint.Head, _head, 1f / AquarisArmour.HeadSize);

        private void BuildAquarisChest()
        {
            HangAquaris(ArmourJoint.Chest, RouteParent(transform, GlyphStones.ToUnity(AquarisArmour.Middle(ArmourJoint.Chest))));
            HangAquaris(ArmourJoint.ArmLeft, _armL);
            HangAquaris(ArmourJoint.ArmRight, _armR);
            HangAquaris(ArmourJoint.ForearmLeft, _elbowL);
            HangAquaris(ArmourJoint.ForearmRight, _elbowR);
        }

        private void BuildAquarisLegs()
        {
            HangAquaris(ArmourJoint.ThighLeft, _legL);
            HangAquaris(ArmourJoint.ThighRight, _legR);
            HangAquaris(ArmourJoint.ShinLeft, _kneeL);
            HangAquaris(ArmourJoint.ShinRight, _kneeR);
        }

        private void BuildAquarisBoots()
        {
            HangAquaris(ArmourJoint.FootLeft, _ankleL != null ? _ankleL : _kneeL);
            HangAquaris(ArmourJoint.FootRight, _ankleR != null ? _ankleR : _kneeR);
        }

        private void HangAquaris(ArmourJoint joint, Transform pivot, float metre = 1f)
        {
            if (pivot == null)
            {
                return;
            }

            var part = AquarisPlates.Hang(joint, pivot, metre);
            part.enabled = _visible;
            _renderers.Add(part);
            ShimmerRenderer(part); // put on under the cloak, it takes the glass at once
            _gear.Add(part.gameObject);
        }
    }
}
