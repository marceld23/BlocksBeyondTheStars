// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The resolution of the ambient occlusion (#4369): full on High, half on Medium (#374 — the SSAO was the whole
    /// frame-time step from Low to Medium). Since URP 17.7 the SSAO takes its settings from the volume stack alone, and
    /// the Downsample switch of the Medium renderer's feature is no longer read. The project's default profile holds the
    /// values every preset shares (<c>DefaultVolumeProfile.asset</c>, full resolution); this component adds a copy of
    /// them with downsampling on to the scene's global volume and switches it with the renderer the preset selects.
    /// Low and Potato render without SSAO, whatever this says.
    /// </summary>
    public sealed class SsaoResolution : MonoBehaviour
    {
        /// <summary>The index of the half-resolution renderer in the URP asset (<see cref="ClientSettings.RendererIndex"/>).</summary>
        public const int HalfRendererIndex = 2;

        private static bool _half;

        private VolumeComponent _override;

        /// <summary>The renderer the cameras were just given: the SSAO's resolution goes with it.</summary>
        public static void Follow(int rendererIndex) => _half = rendererIndex == HalfRendererIndex;

        /// <summary>Adds the half-resolution settings to a scene's global profile, kept up to date by a component on
        /// <paramref name="host"/>.</summary>
        public static void Attach(GameObject host, VolumeProfile profile)
        {
            // From the project's settings: the volume manager knows the profile only once URP has drawn a first frame.
            var defaults = GraphicsSettings.GetRenderPipelineSettings<URPDefaultVolumeProfileSettings>()?.volumeProfile;
            if (defaults == null || !defaults.TryGet<ScreenSpaceAmbientOcclusionVolumeOverride>(out var shared))
            {
                Debug.LogWarning("[SsaoResolution] No SSAO settings in the default volume profile; Medium keeps the full resolution.");
                return;
            }

            var half = Instantiate(shared); // every value as on High ...
            half.downsample = true;         // ... at half the resolution
            half.active = _half;
            profile.components.Add(half);
            host.AddComponent<SsaoResolution>()._override = half;
        }

        private void Update()
        {
            if (_override != null && _override.active != _half)
            {
                _override.active = _half;
            }
        }
    }
}
