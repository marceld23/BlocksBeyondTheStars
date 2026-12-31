// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The "Details (High)" switches (#3061) and the per-preset sun-shadow tier (#3054).</summary>
    public sealed partial class ClientSettings
    {
        // Details (High), epic #3066: one switch per desktop-class extra. They only take effect on the High preset of a
        // desktop client (HighDetails.Active); default on — the preset, not the player, decides who gets them.
        /// <summary>Parallax depth on rock, ore, brick and metal (#3055).</summary>
        public bool HighRelief = true;
        /// <summary>The dense grass carpet on meadows (#3056).</summary>
        public bool HighGrass = true;
        /// <summary>Flowers on meadows (#3056).</summary>
        public bool HighFlowers = true;
        /// <summary>Reflections inside ship and base rooms (#3057).</summary>
        public bool HighRoomReflections = true;
        /// <summary>Scorch marks and impact craters (#3058).</summary>
        public bool HighDecals = true;
        /// <summary>Volumetric sun light, including dust in rooms (#3060), and the headlamps' beams (#3232).</summary>
        public bool HighVolumetricLight = true;
        /// <summary>Headlamp shadows from the blocks around the player (#3233).</summary>
        public bool HighLampShadows = true;
        /// <summary>Real-time indirect light (#4361): sky light through openings, the sun's bounce, the glow of blocks.
        /// Needs a build that carries the technique and a graphics card with compute shaders (<see cref="IndirectLight"/>).</summary>
        public bool HighIndirectLight = true;

        /// <summary>The shadow map by preset (the single URP asset serves every level); its reach is in
        /// <see cref="ApplyTierNumbers"/>. High on a desktop client (#3054) adds two cascades — the asset's 4-split puts them at
        /// ~10/30/70/150 m, so the first cascade gets millimetre texels for crisp contact shadows; the sun's soft-shadow quality
        /// follows in <see cref="Sky"/>. Medium and below reach less far, and a 2048 map is indistinguishable from 4096 there at
        /// half the shadow render cost.</summary>
        private void ApplyShadowTier(UniversalRenderPipelineAsset urp)
        {
            bool desktopHigh = Preset == QualityPreset.High && HighDetails.DesktopClass;
            urp.shadowCascadeCount = desktopHigh ? 4 : 2;
            urp.mainLightShadowmapResolution = Preset >= QualityPreset.High ? 4096 : 2048;
        }

        /// <summary>Whether the edge smoothing after the drawing runs: the player's switch, from Medium on.</summary>
        private bool SmaaOn => Smaa && Preset >= QualityPreset.Medium;

        /// <summary>The numbers of <see cref="GraphicsTierRules"/> that live in the pipeline asset. <see cref="Apply"/> and
        /// <see cref="ApplyCameraLook()"/> both set them: the SMAA switch calls only the second, and Medium's samples hang on it
        /// (#4885).</summary>
        private void ApplyTierNumbers()
        {
            if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset urp)
            {
                return;
            }

            urp.msaaSampleCount = GraphicsTierRules.MsaaSamples((int)Preset, SmaaOn);
            urp.shadowDistance = GraphicsTierRules.ShadowReach((int)Preset, HighDetails.DesktopClass);
        }

        /// <summary>The camera a change of the settings reaches: the world's, or in the main menu the backdrop's. Without the second
        /// the backdrop lost Medium's samples there and got no SMAA for them (#4885).</summary>
        private static UniversalAdditionalCameraData LiveCameraData
        {
            get
            {
                if (ActiveCameraData != null)
                {
                    return ActiveCameraData;
                }

                var backdrop = MenuBackground.Active != null ? MenuBackground.Active.Camera : null; // null until its first frame
                return backdrop != null ? backdrop.GetUniversalAdditionalCameraData() : null;
            }
        }

        /// <summary>Edge smoothing for a camera that draws to the screen but takes nothing else of <see cref="ApplyCameraLook()"/> (the
        /// build editors). It does something only where SMAA stands in for the samples: High's editors keep their four samples and
        /// nothing on top (#4885).</summary>
        public void SmoothEdges(Camera camera)
        {
            if (camera == null || !GraphicsTierRules.SmaaReplacesSamples((int)Preset, SmaaOn)
                || UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset)
            {
                return;
            }

            var cd = camera.GetUniversalAdditionalCameraData();
            cd.renderPostProcessing = true; // SMAA is a part of it; no volume lies over an editor, so nothing else comes with it
            cd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            cd.antialiasingQuality = AntialiasingQuality.High;
        }
    }
}
