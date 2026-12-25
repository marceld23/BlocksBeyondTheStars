// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>How polished and how metallic a model's material is (<c>_Gloss</c>, <c>_Metal</c> of the LitColor shader):
    /// tools, armour, doors and machines catch the sun and mirror the sky; skin, cloth and fur stay matt (0, the default).
    /// The shader reads the values only on the desktop from the Medium preset up (<see cref="Publish"/>).</summary>
    public static class ModelGloss
    {
        private static readonly int GlossId = Shader.PropertyToID("_Gloss");
        private static readonly int MetalId = Shader.PropertyToID("_Metal");

        private static readonly int TierId = Shader.PropertyToID("_Sc_ModelGloss");
        private static readonly int StyleId = Shader.PropertyToID("_Sc_LookStyle");

        public static readonly Vector2 PolishedMetal = new Vector2(0.66f, 0.9f);
        public static readonly Vector2 PaintedMetal = new Vector2(0.55f, 0.45f);
        public static readonly Vector2 Glassy = new Vector2(0.9f, 0f);

        /// <summary>The suit's glove in first person: rubbery, between leather and plastic (<see cref="HeldHandLook"/>).</summary>
        public static readonly Vector2 Glove = new Vector2(0.34f, 0f);

        /// <summary>Hands the shaders the player's settings that count without a world, too (the menu, the previews): whether
        /// models shine on this preset and device, and the look slider. A global, so a change of the preset applies to every
        /// material at once.</summary>
        public static void Publish(QualityPreset preset, float lookStyle)
        {
            Shader.SetGlobalFloat(TierId, HighDetails.DesktopClass && preset >= QualityPreset.Medium ? 1f : 0f);
            GameLook.Style = lookStyle;
            Shader.SetGlobalVector(StyleId, GameLook.StyleVector);
        }

        /// <summary>x = gloss, y = metal of a held tool's material (<see cref="HeldMaterials"/>).</summary>
        public static Vector2 Of(string material)
        {
            switch (material)
            {
                case HeldMaterials.Metal: return PolishedMetal;
                case HeldMaterials.DarkMetal: return new Vector2(0.60f, 0.8f);
                case HeldMaterials.Carbon: return new Vector2(0.55f, 0.35f);
                case HeldMaterials.Glass: return Glassy;
                case HeldMaterials.Crystal: return new Vector2(0.85f, 0f);
                case HeldMaterials.Plastic: return new Vector2(0.48f, 0f);
                case HeldMaterials.Bone: return new Vector2(0.30f, 0f);
                case HeldMaterials.Leather: return new Vector2(0.24f, 0f);
                case HeldMaterials.Wood: return new Vector2(0.20f, 0f);
                case HeldMaterials.Rubber: return new Vector2(0.20f, 0f);
                case HeldMaterials.Stone: return new Vector2(0.08f, 0f);
                default: return Vector2.zero;
            }
        }

        public static void Apply(Material material, Vector2 glossAndMetal)
        {
            if (material != null && material.HasProperty(GlossId))
            {
                material.SetFloat(GlossId, glossAndMetal.x);
                material.SetFloat(MetalId, glossAndMetal.y);
            }
        }
    }
}
