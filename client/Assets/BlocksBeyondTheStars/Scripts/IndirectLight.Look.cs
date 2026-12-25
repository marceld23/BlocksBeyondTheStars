// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Shared.Definitions;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlocksBeyondTheStars.Client
{
    // How the traced light fits the look (the numbers: IndirectLightRules).
    //   - Light and shade part in hue. The rays take their sky from the render settings' ambient colour, which is the haze's
    //     colour — orange in the evening. For the lit gameplay camera alone that colour is swapped for one as bright that goes a
    //     part of the way to the hue the open shade has everywhere else (IndirectLightRules.ShadeHueMost), and the block shader
    //     leans the traced light of open shade the same way.
    //   - Melt, crystals and glowing plants light what stands around them: they shine stronger into the rays than their own
    //     faces look, dark rock takes that light with its lifted colour, and at night more of the baked light stays.
    public sealed partial class IndirectLight
    {
        /// <summary>What kind of light a glowing block gives the rays.</summary>
        private enum RayGlow : byte
        {
            Plain,
            Melt,
            Natural,
        }

        private const float RayDaySeconds = 1.5f; // the shortest time between two refills of the glow table

        private static readonly int LookShareId = Shader.PropertyToID("_Sc_IndirectLight2");
        private static readonly int ShadeSkyId = Shader.PropertyToID("_Sc_AmbSky");
        private static readonly int LookDayId = Shader.PropertyToID("_Sc_LookDay");
        private static readonly int LookSunDirId = Shader.PropertyToID("_Sc_LookSunDir");

        private static float[] _glowLevels = Array.Empty<float>();
        private static RayGlow[] _glowKinds = Array.Empty<RayGlow>();
        private static float _rayDay, _nextRayDay, _underground;
        private static bool _crystalGround;
        private static bool _coolShadeOff, _meltLightOff; // the switches as last published
        private static bool _hueLent;
        private static Color _ownAmbient;

        private static RayGlow KindOf(BlockDefinition def)
            => def.Key == "lava" ? RayGlow.Melt
                : def.Category == "flora" || (def.Category == "ore" && def.Key.EndsWith("crystal", StringComparison.Ordinal)) ? RayGlow.Natural
                : RayGlow.Plain;

        /// <summary>The block shader's side; with a switch off (<see cref="GameLook.CoolShadeOff"/>,
        /// <see cref="GameLook.MeltLightOff"/>) its part is 0 and the traced light lies on the blocks as it comes.</summary>
        private static void PublishLook(bool active)
        {
            _coolShadeOff = GameLook.CoolShadeOff;
            Shader.SetGlobalVector(LookShareId, active
                ? new Vector4(
                    _coolShadeOff ? 0f : IndirectLightRules.ShadeLean,
                    _meltLightOff ? 0f : IndirectLightRules.NaturalNightShare,
                    _meltLightOff ? 0f : 1f,
                    0f)
                : Vector4.zero);
        }

        /// <summary>Where the player is, every frame from <see cref="Sky"/>: how far under rock (0..1), and whether this world's
        /// whole ground is crystal, where crystals light each other enough and keep the glow they show.</summary>
        internal static void SetGlowPlace(float underground, bool crystalGround)
        {
            _underground = underground;
            _crystalGround = crystalGround;
        }

        /// <summary>Every frame while the light is on: the glow table follows the day in steps, and both parts follow their
        /// switches.</summary>
        private static void KeepLook()
        {
            Vector4 look = Shader.GetGlobalVector(LookDayId);
            float sunHeight = Shader.GetGlobalVector(LookSunDirId).y;
            float day = _crystalGround ? 1f : IndirectLightRules.RayDay(IndirectLightRules.GlowDay(look.x, sunHeight, look.y, _underground));
            bool stepped = !Mathf.Approximately(day, _rayDay) && Time.unscaledTime >= _nextRayDay;
            if (stepped || _meltLightOff != GameLook.MeltLightOff)
            {
                _rayDay = day;
                _nextRayDay = Time.unscaledTime + RayDaySeconds;
                FillGlowTable();
                TouchMaterials();
            }
            else if (_coolShadeOff != GameLook.CoolShadeOff)
            {
                PublishLook(true);
            }
        }

        /// <summary>Writes the glow table: each tile's own glow times the gain of its kind at this time of day.</summary>
        private static void FillGlowTable()
        {
            _meltLightOff = GameLook.MeltLightOff;
            var table = new float[_glowLevels.Length];
            for (int i = 0; i < table.Length; i++)
            {
                table[i] = _glowLevels[i] * (_meltLightOff ? 1f
                    : IndirectLightRules.RayGain(_glowKinds[i] == RayGlow.Melt, _glowKinds[i] == RayGlow.Natural, _rayDay));
            }

            _tileGlow.SetPixelData(table, 0);
            _tileGlow.Apply(updateMipmaps: false);
            Shader.SetGlobalTexture(TileGlowId, _tileGlow);
            PublishLook(Active);
        }

        /// <summary>For the frame of the lit gameplay camera only: the rays' sky as bright as it is, part of the way to the hue of the
        /// open shade (<see cref="IndirectLightRules.ShadeHueShare"/>). Unity reads it while the frame is recorded; <see cref="OnEndCamera"/> gives the render settings their colour back, so
        /// everything else that reads it sees what <see cref="Sky"/> set.</summary>
        private static void LendShadeHue()
        {
            float share = GameLook.CoolShadeOff ? 0f : IndirectLightRules.ShadeHueShare(Shader.GetGlobalVector(LookDayId).x);
            if (share <= 0f)
            {
                return;
            }

            Vector4 shade = Shader.GetGlobalVector(ShadeSkyId); // linear, as the shaders take it
            var hue = new Color(shade.x, shade.y, shade.z);
            float level = Luma(hue);
            if (level <= 1e-4f)
            {
                return;
            }

            _ownAmbient = RenderSettings.ambientLight;
            Color own = _ownAmbient.linear;
            Color lent = Color.Lerp(own, hue * (Luma(own) / level), share).gamma;
            lent.a = _ownAmbient.a;
            RenderSettings.ambientLight = lent;
            _hueLent = true;
        }

        private static void OnEndCamera(ScriptableRenderContext context, Camera camera)
        {
            if (_hueLent)
            {
                _hueLent = false;
                RenderSettings.ambientLight = _ownAmbient;
            }
        }
    }
}
