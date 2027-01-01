// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.Aquaris;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The plates of the Aquaris armour on one joint of a figure (#4930): a shared mesh on a shared material that breathes by its
    /// transform alone. Meshes and material are made once for the whole game (<see cref="AquarisArmour"/>), whoever wears them.
    /// </summary>
    public sealed class AquarisPlates : MonoBehaviour
    {
        /// <summary>How bright the signs of worn plates are: a glimmer, dimmer than on a living technician.</summary>
        private const float Glow = 0.5f;

        /// <summary>Further away than this nobody sees six millimetres.</summary>
        private const float BreathesWithin = 20f;

        private static readonly Dictionary<(ArmourJoint Joint, bool Rounded), Mesh> Meshes = new Dictionary<(ArmourJoint Joint, bool Rounded), Mesh>();
        private static Material _material;

        private ArmourJoint _joint;
        private float _frame;

        /// <summary>Hangs the plates of <paramref name="joint"/> on <paramref name="pivot"/>. <paramref name="metre"/> is a metre in the
        /// pivot's frame (the head is a scaled cube).</summary>
        public static MeshRenderer Hang(ArmourJoint joint, Transform pivot, float metre)
        {
            if (_material == null)
            {
                _material = GlyphStones.NewMaterial(Glow);
            }

            var renderer = GlyphStones.Part("Aquaris" + joint, pivot, MeshOf(joint), _material);
            renderer.transform.localPosition = GlyphStones.ToUnity(AquarisArmour.Middle(joint)) * metre;
            renderer.transform.localScale = Vector3.one * metre;
            var plates = renderer.gameObject.AddComponent<AquarisPlates>();
            plates._joint = joint;
            plates._frame = metre;
            return renderer;
        }

        private static Mesh MeshOf(ArmourJoint joint)
        {
            var key = (joint, GlyphStones.Rounded);
            if (!Meshes.TryGetValue(key, out var mesh) || mesh == null)
            {
                mesh = GlyphStones.ToMesh(AquarisArmour.Mesh(joint, GlyphStones.Cut), "Aquaris" + joint);
                Meshes[key] = mesh;
            }

            return mesh;
        }

        private void Update()
        {
            var cam = Camera.main;
            bool still = FxKit.ReducedEffects || cam == null || (cam.transform.position - transform.position).sqrMagnitude > BreathesWithin * BreathesWithin;
            transform.localScale = _frame * (still ? Vector3.one : GlyphStones.ToUnity(AquarisArmour.Stretch(_joint, Time.timeAsDouble)));
        }
    }
}
