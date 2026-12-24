// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The light of the flight view: neutral light from the side of the system's star, the faint cool glow of the gas
    /// clouds on the other. Hulls and models (stations, raiders, suits) get the same light, so they look like one scene, and
    /// nothing of the last planet's ambient colours, mirrored sky or shadow direction comes along.</summary>
    public sealed partial class Sky
    {
        /// <summary>The ambient and the star's share on a hull (on a planet <see cref="GameLook.AmbShare"/> and
        /// <see cref="GameLook.SunShare"/>) and the ambient from below: without air there is little to fill the shade, but every
        /// panel on the side away from the star stays readable.</summary>
        private const float SpaceAmbient = 0.86f, SpaceSun = 1.20f, SpaceBelow = 0.80f;

        /// <summary>The glow the shaded side takes at full strength (luminance about 1); the look slider sets how much of it.</summary>
        private static readonly Color SpaceShade = new Color(0.96f, 0.98f, 1.18f);

        private void PublishSpaceLook()
        {
            Vector3 toStar = (SpaceSunDir.sqrMagnitude > 1e-4f ? SpaceSunDir : new Vector3(0.4f, 0.7f, -0.55f)).normalized;
            var shade = Color.Lerp(Color.white, SpaceShade, Mathf.Clamp01(GameLook.AmbSatNow));

            PublishLookLight(StarLight.Key, shade, 1f, SpaceAmbient, SpaceSun); // the same light as on the hull (_Sc_Light, Sky.Update)
            Shader.SetGlobalVector(AmbGroundId, new Vector4(shade.r * SpaceBelow, shade.g * SpaceBelow, shade.b * SpaceBelow, 1f));
            CloudShadeHue = shade;
            Shader.SetGlobalVector(SkyZenithId, Vector4.zero);
            Shader.SetGlobalVector(LookDayId, Vector4.zero);  // no day and no evening: the star lights by the plain cosine at every height
            Shader.SetGlobalVector(FogSunId, Vector4.zero);   // no glow around a planet's sun in the mirrored sky
            Shader.SetGlobalVector(GlowHazeId, Vector4.zero); // no lava field's glow in the lamp light on a hull
            MeltAir.Off();
            IndirectLight.SetOpenDay(0f);                     // the shade on a hull is the same whatever the hour of the take-off

            var mirrored = new Color(0.09f, 0.12f, 0.20f, 1f); // what polished metal mirrors out here
            Shader.SetGlobalColor(SkyId, mirrored);
            Shader.SetGlobalColor(FogSkyId, mirrored);
            PublishLookSun(toStar, 1f);
            if (_sun != null)
            {
                _sun.transform.rotation = Quaternion.LookRotation(-toStar); // the hull's own shadows fall away from the star
                _sun.shadowStrength = GameLook.PlainShadowStrength;
            }
        }
    }
}
