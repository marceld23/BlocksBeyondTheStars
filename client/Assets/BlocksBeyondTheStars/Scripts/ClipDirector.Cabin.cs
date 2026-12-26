// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Geometry;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The "cabin" camera of a still: aboard the parked ship from its rear hatch forward and a little down, so the deck, the walls and the
    /// lamps are all in the picture. The cockpit's own view shows hardly any floor.</summary>
    public sealed partial class ClipDirector
    {
        /// <summary>Where it stands in the ship: in the middle of its width, 1.6 m over the lowest deck, 1.3 m in front of the hull's back.</summary>
        private const float CabinEye = 2.6f, CabinBack = 1.3f;

        /// <summary>How far it looks down when the clip names no angle.</summary>
        private const float CabinPitch = 20f;

        /// <summary>False when no ship is parked. The clip's <c>camHeight</c>, <c>camSide</c> and <c>camBack</c> move it from there, for ships
        /// with a higher deck; a spot inside a block goes forward until it is free. The player stays aboard, so the light and the eye are
        /// those of the cabin.</summary>
        private bool ComputeCabinPose(ClipSpec clip, out Vector3 pos, out Quaternion rot)
        {
            pos = default;
            rot = Quaternion.Euler(Mathf.Abs(clip.camPitch) > 0.001f ? clip.camPitch : CabinPitch, 0f, 0f);
            LandedShipModel ship = NearestShip(out Vector3 origin);
            if (ship == null)
            {
                return false;
            }

            LookProbe.FocusBlurOff = true; // it would focus on what the player looks at
            var local = new Vector3((ship.Width * 0.5f) + clip.camSide, CabinEye + clip.camHeight, CabinBack - clip.camBack);
            while (local.z < ship.Length && !ship.Get(CellOf(local)).IsAir)
            {
                local.z += 0.25f;
            }

            pos = origin + local;
            return true;
        }

        private LandedShipModel NearestShip(out Vector3 origin)
        {
            LandedShipModel nearest = null;
            origin = default;
            if (_boot == null)
            {
                return null;
            }

            float least = float.MaxValue;
            foreach (var ship in _boot.LandedShips.Values)
            {
                var lo = new Vector3(_boot.SceneX(ship.Origin.X), ship.Origin.Y, _boot.SceneZ(ship.Origin.Z)); // the copy LandedShipView draws
                float away = (lo + (new Vector3(ship.Width, ship.Height, ship.Length) * 0.5f) - _boot.PlayerPosition).sqrMagnitude;
                if (away < least)
                {
                    (nearest, origin, least) = (ship, lo, away);
                }
            }

            return nearest;
        }

        private static Vector3i CellOf(Vector3 p)
            => new Vector3i(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y), Mathf.FloorToInt(p.z));
    }
}
