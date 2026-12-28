// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// #4741: the repaired Guardian of a police station (<see cref="RepairedGuardianLook"/>). Called once, right after
    /// <see cref="Build"/>: the police band, the badge and the light bar, and the pupils in the same self-lit blue. Plain
    /// parts of the figure — no state of their own, no texture, no light, nothing per frame.
    /// </summary>
    public sealed partial class PlayerAvatar
    {
        public void SetRepairedGuardianLook()
        {
            var materials = new Dictionary<int, Material>();
            foreach (var p in RepairedGuardianLook.Parts)
            {
                AddCube("Police" + p.Name, TownLifePivot(p.Anchor), p.Box, RepairedGuardianMaterial(materials, p.Rgb));
            }

            foreach (var feature in _faceFeatures)
            {
                if (feature == null || (feature.name != "PupilL" && feature.name != "PupilR"))
                {
                    continue;
                }

                var r = feature.GetComponent<Renderer>();
                if (r != null)
                {
                    r.sharedMaterial = RepairedGuardianMaterial(materials, RepairedGuardianLook.Light);
                }

                feature.transform.localScale = new Vector3(0.12f, 0.11f, 0.03f);
            }
        }

        private Material RepairedGuardianMaterial(Dictionary<int, Material> made, int rgb)
        {
            if (!made.TryGetValue(rgb, out var material))
            {
                material = OwnLit(RgbColour(rgb), null);
                if (rgb == RepairedGuardianLook.Light && material.HasProperty("_Floor"))
                {
                    material.SetFloat("_Floor", 1f); // fully lit from every side, at night too (see SetGuardianLook)
                }

                made[rgb] = material;
            }

            return material;
        }
    }
}
