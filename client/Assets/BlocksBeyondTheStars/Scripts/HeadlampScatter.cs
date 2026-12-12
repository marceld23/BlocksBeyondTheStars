// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The suit lamp's scattered light (#4359): the spot the own beam lights sends a share of that light back, so a cave
    /// is no longer black beside the beam. Where the beam's axis meets a block — the same walk the eye adaptation takes
    /// (<see cref="AtmosphereProbe"/>) — a small light stands a little off the lit face; the lamp shader adds it to the
    /// beam (<c>BbtsLampBounce</c> in <c>Headlamp.hlsl</c>). It is the lamp's own maths, so it runs on every graphics
    /// tier and in the browser, and it costs one block walk a frame and a few shader instructions. It casts no shadow:
    /// it is a soft fill of a few percent of the beam. The rules are in <see cref="HeadlampRules.ScatterStrength"/>.
    /// </summary>
    public static class HeadlampScatter
    {
        private static readonly Vector3[] FaceNormals =
        {
            Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back, // VoxelHit.Face
        };

        private static float _strength;
        private static Vector3 _at;
        private static Vector3 _normal = Vector3.up;
        private static ClientWorld _world;
        private static Func<int, int, int, bool> _solid;

        /// <summary>Follows the own lamp for this frame; call it after the lamp was published
        /// (<see cref="Headlamp.PublishLocal"/>). With the lamp off the light eases out and then costs nothing.</summary>
        public static void Tick(ClientWorld world)
        {
            bool lit = Headlamp.LocalLit && world != null;
            if (!lit && _strength <= 0f)
            {
                _world = null; // dark: nothing holds on to a world that may have been left
                _solid = null;
                return;
            }

            float target = 0f;
            Vector3 at = _at, normal = _normal;
            if (lit && BeamSpot(world, out var spot, out var face, out float distance))
            {
                at = spot;
                normal = face;
                target = HeadlampRules.ScatterStrength(distance, Headlamp.Range, Headlamp.SourceRadius);
            }

            float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime / HeadlampRules.ScatterEaseSeconds);
            if (_strength < 1e-5f)
            {
                _at = at; // out of the dark: the spot starts where the beam is
                _normal = normal;
            }
            else
            {
                _at = Vector3.Lerp(_at, at, k);
                _normal = Vector3.Slerp(_normal, normal, k).normalized;
            }

            _strength = Mathf.Lerp(_strength, target, k);
            if (_strength < 1e-5f && target <= 0f)
            {
                _strength = 0f;
            }

            Headlamp.PublishBounce(_at, _normal, _strength, HeadlampRules.ScatterSoftRadius);
        }

        /// <summary>Where the beam's axis meets a block: the light's place (off the lit face), that face's outward
        /// normal and the distance from the lamp. False when the beam meets nothing within the lamp's range.</summary>
        private static bool BeamSpot(ClientWorld world, out Vector3 spot, out Vector3 normal, out float distance)
        {
            if (!ReferenceEquals(world, _world))
            {
                _world = world;
                _solid = (x, y, z) => world.TryGetBlock(x, y, z, out var id) && !id.IsAir;
            }

            Vector3 from = Headlamp.LocalPosition, axis = Headlamp.LocalAxis;
            Vector3 to = from + (axis * Headlamp.Range);
            if (!VoxelRay.Cast(_solid, from.x, from.y, from.z, to.x, to.y, to.z, out var hit))
            {
                spot = default;
                normal = Vector3.up;
                distance = float.PositiveInfinity;
                return false;
            }

            normal = FaceNormals[Mathf.Clamp(hit.Face, 0, 5)];
            distance = hit.Distance;
            spot = from + (axis * hit.Distance) + (normal * HeadlampRules.ScatterLift);
            return true;
        }
    }
}
