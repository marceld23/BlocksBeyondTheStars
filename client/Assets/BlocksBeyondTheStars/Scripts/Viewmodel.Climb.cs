// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The climbing hands in the first-person view (#2287), in the avatar's rhythm (#2193, <c>PlayerAvatar.Climb.cs</c>): vertical
    /// plus sideways travel advance the hand-over-hand phase. The poses and the arm's length are <see cref="ClimbHandPose"/>; this
    /// part turns them into the two holders and keeps the hands in front of whatever they climb.
    /// </summary>
    public sealed partial class Viewmodel
    {
        /// <summary>Poses one climbing hand (<paramref name="side"/> +1 right, −1 left). <paramref name="rise"/> 0..1 brings it up
        /// from below the view during the swap.</summary>
        private void PoseClimbHand(Transform holder, float side, float dt, float vy, float speed, float rise)
        {
            float time = Time.time;
            ClimbHandPose.Pose pose;
            if (_climbPullUp)
            {
                pose = ClimbHandPose.PullUp(side, time);
            }
            else if (_climbSliding)
            {
                pose = ClimbHandPose.Slide(side, time);
            }
            else
            {
                float travel = Mathf.Abs(vy) + speed;
                _climbPhase += dt * travel * 3.2f; // the avatar's rate: both views keep one rhythm
                pose = ClimbHandPose.Climb(side, _climbPhase, Mathf.Clamp01(travel / 1.2f), _climbStrain, time);
            }

            var p = new Vector3(pose.Position.X, pose.Position.Y - (SinkDepth * (1f - rise)), pose.Position.Z);
            var turn = Quaternion.Euler(pose.Euler.X, pose.Euler.Y, pose.Euler.Z);
            var at = Compensated(p);
            float fit = HandFit(at, turn, side);
            holder.localPosition = at * fit;
            holder.localRotation = turn;
            holder.localScale = Vector3.one * (_fovScale * fit);
        }

        private static readonly Bounds[] _plates = new Bounds[LadderPlate.MaxInReach]; // filled anew for each hand

        /// <summary>
        /// How far the hand at <paramref name="at"/> has to come toward the eye so that no part of it is inside the wall, a second
        /// wall in a corner or an overhang (1 = not at all): a ray from the eye to each of its corners. A ladder has no collider for
        /// the rays, so its plates are asked for (<see cref="LadderPlate"/>). Moving the hand along these rays and shrinking it alike keeps its picture exactly as it was (<see cref="ClimbHandPose.Fit"/>), so nothing jumps on the
        /// screen when the wall ends or the player looks around.
        /// </summary>
        private float HandFit(Vector3 at, Quaternion turn, float side)
        {
            const int mask = Physics.DefaultRaycastLayers;
            float size = ItemScale * _fovScale, fit = 1f;
            var eye = transform.position;
            var probes = ClimbHandPose.Probes;
            int plates = LadderPlate.InReach(Game, eye, _plates);
            for (int i = 0; i < probes.Count; i++)
            {
                var corner = at + (turn * (new Vector3(probes[i].X * side, probes[i].Y, probes[i].Z) * size));
                float reach = corner.magnitude;
                var way = transform.TransformDirection(corner);
                for (int p = 0; p < plates; p++)
                {
                    if (_plates[p].IntersectRay(new Ray(eye, way), out float toPlate))
                    {
                        fit = Mathf.Min(fit, ClimbHandPose.Fit(reach, toPlate));
                    }
                }

                if (Physics.Raycast(eye, way, out var hit, reach + ClimbHandPose.Gap,
                        mask & PlayerController.WorldRayMask, QueryTriggerInteraction.Ignore))
                {
                    fit = Mathf.Min(fit, ClimbHandPose.Fit(reach, hit.distance));
                }
            }

            return fit;
        }

        /// <summary>Both holders back at the size of the field of view, for the item that takes them over.</summary>
        private void ResetHandSize()
        {
            _holder.localScale = Vector3.one * _fovScale;
            if (_holderL != null)
            {
                _holderL.localScale = Vector3.one * _fovScale;
            }
        }
    }
}
