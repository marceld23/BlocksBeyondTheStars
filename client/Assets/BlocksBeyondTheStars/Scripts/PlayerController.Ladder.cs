// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The climber's place on a ladder (the climb itself is part of <c>Move</c>, #126).</summary>
    public sealed partial class PlayerController
    {
        /// <summary>
        /// Keeps a climbing body in front of the ladder's plate (<see cref="LadderRules"/>): the plate has no collider, and pushing
        /// forward used to press the climber into it. Only the way toward the ladder's wall is held; along the wall, back and up
        /// stay as they are. It counts while the chest is beside the ladder — over its top the body moves up to the wall again, and
        /// steps off onto the ledge as it always did.
        /// </summary>
        private void KeepOffLadder(ref Vector3 move)
        {
            var p = transform.position;
            int x = Mathf.FloorToInt(p.x), z = Mathf.FloorToInt(p.z);
            int face = LadderPlate.UpFaceAt(Game, x, Mathf.FloorToInt(p.y + 1.1f), z);
            if (face < 0)
            {
                return;
            }

            var (dx, _, dz) = ShapeCode.FaceDirection(face); // away from the wall
            float fromWall = dx != 0 ? (dx > 0 ? p.x - x : x + 1f - p.x) : (dz > 0 ? p.z - z : z + 1f - p.z);
            float toward = -((move.x * dx) + (move.z * dz));
            float taken = toward - LadderRules.Toward(toward, fromWall, Time.deltaTime);
            move.x += dx * taken;
            move.z += dz * taken;
        }
    }
}
