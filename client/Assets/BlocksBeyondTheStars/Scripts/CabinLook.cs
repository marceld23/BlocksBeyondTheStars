// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The quieter look of a ship's cabin on a desktop from Medium up: the light in the heal tank and the selection frame
    /// while E acts on something else. The low tiers, phones, tablets and the browser keep what they had.
    /// </summary>
    public static class CabinLook
    {
        /// <summary>Set by the look probe's switch "cabin": the flat capsule and the full frame again.</summary>
        public static bool Off;

        public static bool On => !Off && HighDetails.DesktopClass && FxKit.Preset >= QualityPreset.Medium;

        /// <summary>The colour of the heal tank's light (sRGB).</summary>
        public static readonly Color HealColour = new Color(0.42f, 0.88f, 1f, 1f);

        // From inside the collar on the plinth up to under the cap's lip, a little inside both.
        private const float LightFoot = 0.14f, LightTop = 1.38f, LightRadius = 0.24f;
        private const int Sides = 32;

        private static Mesh _tube;

        /// <summary>
        /// The heal tank's light under <paramref name="parent"/>: a column that is brightest in its middle and at its foot and
        /// fades to nothing at its sides, where the capsule was one flat blue slab with a hard outline across whatever stood
        /// behind it. <see cref="FitHealLight"/> gives it its height. Null (the capsule stays) without the shader.
        /// </summary>
        public static MeshRenderer AddHealLight(Transform parent)
        {
            var material = FxKit.Cached("BlocksBeyondTheStars/FxShell", "heal light", m =>
            {
                m.SetColor("_Color", ShaderColor.Srgb(HealColour));
                m.SetFloat("_Intensity", 0.1f); // two sides of light over a dark cabin: a glow, never a wall of colour
                m.SetFloat("_RimPower", 1.6f);
                m.SetFloat("_Fill", 0f);
                m.SetFloat("_Soft", 1f);
            });
            if (material == null || !material.HasProperty("_Soft"))
            {
                return null;
            }

            var go = new GameObject("HealLight");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, LightFoot, 0f);
            FitHealLight(go.transform, lowCeiling: false);
            go.AddComponent<MeshFilter>().sharedMesh = Tube();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return mr;
        }

        /// <summary>Lets the light end under the tank's cap or — <paramref name="lowCeiling"/> — under a lamp or a ceiling one
        /// block up, where the cap is out of sight: cut off by it, the column would show a hard edge.</summary>
        public static void FitHealLight(Transform light, bool lowCeiling)
            => light.localScale = new Vector3(LightRadius, (lowCeiling ? 1f : LightTop) - LightFoot, LightRadius);

        /// <summary>An open tube of radius 1 from y 0 to 1, its normals straight out.</summary>
        private static Mesh Tube()
        {
            if (_tube != null)
            {
                return _tube;
            }

            var verts = new Vector3[(Sides + 1) * 2];
            var normals = new Vector3[verts.Length];
            var tris = new int[Sides * 6];
            for (int s = 0; s <= Sides; s++)
            {
                float a = s / (float)Sides * Mathf.PI * 2f;
                var around = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                verts[s * 2] = around;
                verts[(s * 2) + 1] = around + Vector3.up;
                normals[s * 2] = normals[(s * 2) + 1] = around;
                if (s == Sides)
                {
                    break;
                }

                int v = s * 2, t = s * 6;
                tris[t] = v;
                tris[t + 1] = v + 1;
                tris[t + 2] = v + 2;
                tris[t + 3] = v + 2;
                tris[t + 4] = v + 1;
                tris[t + 5] = v + 3;
            }

            _tube = new Mesh { name = "HealLightTube", vertices = verts, normals = normals, triangles = tris, hideFlags = HideFlags.HideAndDontSave };
            _tube.RecalculateBounds();
            return _tube;
        }
    }
}
