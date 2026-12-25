// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>Tells the renderers of a finished animal where they sit on its body (<see cref="CreatureBodyShade"/>), so that the
    /// shader shades the whole animal instead of box by box. The values go into the renderers' own shader value: no material and
    /// no property block of their own, so the parts go on being drawn in one batch. A renderer without a value looks as before.</summary>
    internal static class CreaturePartMarks
    {
        private static readonly int BeastId = Shader.PropertyToID("_Beast");
        private static readonly int FurredId = Shader.PropertyToID("_Furred");

        // The coats under felt, one per coat: a part's belly, snout or toes share its renderer but not this material, and stay as light
        // as they are. They live as long as the shared coats they are copies of.
        private static readonly Dictionary<Material, Material> UnderFelt = new Dictionary<Material, Material>();

        private static readonly string[] TrunkNames = { "Body", "Belly", "Torso", "Chest", "Rump", "Hips", "Pelvis", "Waist", "Abdomen", "Thorax", "Hump", "Core", "Seg", "Disc" };
        private static readonly string[] ThinNames = { "Ear", "Fin", "Wing", "Panel", "Web", "Glide", "Sail", "Petal", "Crest", "Dorsal", "Fluke", "Comb", "Lobe", "Ruff" };

        /// <summary>Marks the parts of one body. Called when it is finished and its parts still stand in their rest pose. The animal may
        /// already have its place, its size and a tilt (a body is built anew when the animal changes): it is measured upright.
        /// <paramref name="deepFur"/> = its fur is dark between the hairs.</summary>
        public static void Mark(GameObject root, IReadOnlyList<Renderer> renderers, bool deepFur)
        {
            if (LookProbe.AnimalsOff || root == null)
            {
                return;
            }

            var upright = Matrix4x4.Rotate(Quaternion.Inverse(root.transform.rotation));
            var marked = new List<Renderer>(renderers.Count);
            var parts = new List<CreatureBodyShade.Part>(renderers.Count);
            var boxes = new List<bool>(renderers.Count);
            foreach (var renderer in renderers)
            {
                if (renderer != null && IsHide(renderer.sharedMaterial))
                {
                    marked.Add(renderer);
                    parts.Add(PartOf(renderer, upright, out bool box));
                    boxes.Add(box);
                }
            }

            if (marked.Count == 0)
            {
                return;
            }

            var shades = CreatureBodyShade.Measure(parts);
            for (int i = 0; i < marked.Count; i++)
            {
                // The shader counts from the part's origin, which is the middle of a box but not of every mesh.
                float origin = shades[i].Height + (shades[i].Slope * (HeightOf(marked[i].transform, upright) - parts[i].Middle.Y));
                var own = new CreatureBodyShade.Shade(origin, shades[i].Slope, boxes[i] ? shades[i].Joined : 0, shades[i].Reach);
                MarkPart(marked[i], own, parts[i].Thin, deepFur);
            }

            MarkFeathers(root, parts, upright);
        }

        /// <summary>True for a part in an animal's own skin; eyes, jelly and lamps have a light of their own.</summary>
        private static bool IsHide(Material material) => material != null && material.HasProperty(BeastId) && material.GetFloat(BeastId) > 0f;

        private static float HeightOf(Transform part, in Matrix4x4 upright) => upright.MultiplyPoint3x4(part.position).y;

        private static CreatureBodyShade.Part PartOf(Renderer renderer, in Matrix4x4 upright, out bool box)
        {
            var m = upright * renderer.transform.localToWorldMatrix;
            var filter = renderer.GetComponent<MeshFilter>();
            var bounds = filter != null && filter.sharedMesh != null ? filter.sharedMesh.bounds : new Bounds(Vector3.zero, Vector3.one);

            // The boxes are unit cubes, with toes or a patch in the same mesh a little more; a mesh of its own is as big as it is. A
            // piece of the trunk goes down as far as its mesh: its belly hangs below the box of its coat, and there the body ends.
            string name = renderer.gameObject.name;
            bool trunk = StartsWithAny(name, TrunkNames);
            box = Near(bounds.extents.x) && (Near(bounds.extents.y) || (trunk && bounds.extents.y < 1.4f)) && Near(bounds.extents.z);
            Vector3 centre = box ? Vector3.zero : bounds.center, half = box ? Vector3.one * 0.5f : bounds.extents;
            if (box && trunk)
            {
                float below = Mathf.Min(-0.5f, bounds.min.y);
                (centre.y, half.y) = ((0.5f + below) * 0.5f, (0.5f - below) * 0.5f);
            }

            Vector3 x = m.GetColumn(0) * half.x, y = m.GetColumn(1) * half.y, z = m.GetColumn(2) * half.z;
            return new CreatureBodyShade.Part(Plain(m.MultiplyPoint3x4(centre)), Plain(x), Plain(y), Plain(z),
                trunk, IsThin(name, x.magnitude, y.magnitude, z.magnitude));

            static bool Near(float extent) => extent > 0.35f && extent < 0.85f;
        }

        /// <summary>An ear, a fin, a crest or a wing's skin, by its name and by being flat: the sun shines through it.</summary>
        private static bool IsThin(string name, float x, float y, float z)
        {
            float least = Mathf.Min(x, Mathf.Min(y, z)), most = Mathf.Max(x, Mathf.Max(y, z));
            float middle = x + y + z - least - most;
            return least < 0.4f * middle && StartsWithAny(name, ThinNames);
        }

        private static bool StartsWithAny(string name, string[] beginnings)
        {
            foreach (string beginning in beginnings)
            {
                if (name.StartsWith(beginning, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private static void MarkPart(Renderer renderer, in CreatureBodyShade.Shade own, bool thin, bool deepFur)
        {
            bool felt = false;
            var at = renderer.transform;
            for (int i = 0; i < at.childCount; i++)
            {
                var child = at.GetChild(i);
                if (child.name.Length > 0 && child.name[0] == CoatMotion.Mark && child.TryGetComponent<MeshRenderer>(out var coat))
                {
                    felt = deepFur;
                    Set(coat, CreatureBodyShade.Pack(own, deepFur, false)); // the fur is shaded like the skin it grows on
                }
            }

            Set(renderer, CreatureBodyShade.Pack(own, felt, thin));
            if (felt)
            {
                var materials = renderer.sharedMaterials;
                materials[0] = CoatUnderFelt(materials[0]); // the part's own; what is baked onto it comes after
                renderer.sharedMaterials = materials;
            }
        }

        private static Material CoatUnderFelt(Material coat)
        {
            if (!UnderFelt.TryGetValue(coat, out var under) || under == null)
            {
                under = new Material(coat);
                under.SetFloat(FurredId, 1f);
                UnderFelt[coat] = under;
            }

            return under;
        }

        /// <summary>The feathers of a wing, a tail or a crest hang on a joint and not on a part: they take the body's height at
        /// their root.</summary>
        private static void MarkFeathers(GameObject root, IReadOnlyList<CreatureBodyShade.Part> parts, in Matrix4x4 upright)
        {
            foreach (var coat in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (coat.name.Length > 0 && coat.name[0] == CoatMotion.Mark && !coat.transform.parent.TryGetComponent<MeshRenderer>(out _))
                {
                    float height = CreatureBodyShade.HeightAt(parts, HeightOf(coat.transform, upright));
                    Set(coat, CreatureBodyShade.Pack(new CreatureBodyShade.Shade(height, 0f, 0, 0f), false, false));
                }
            }
        }

        private static void Set(Renderer renderer, uint value)
        {
            if (renderer is MeshRenderer mesh)
            {
                mesh.SetShaderUserValue(value);
            }
        }

        private static System.Numerics.Vector3 Plain(Vector3 v) => new System.Numerics.Vector3(v.x, v.y, v.z);
    }
}
