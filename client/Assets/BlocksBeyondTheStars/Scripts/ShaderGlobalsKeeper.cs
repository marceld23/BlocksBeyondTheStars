// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;
using UnityEngine.Rendering;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Keeps the scene as it is while the first-start film shows its landscape: every value the world's views publish to the shaders, the
    /// engine's own fog and ambient light, and the camera. <see cref="Restore"/> puts it back, so the first real world finds what it
    /// finds without the film. Textures, arrays and what the settings own stay out: a texture belongs to who made it, an array counts
    /// only with its number, which is kept (<c>FilmLandscapeWiringTests</c> knows the list and fails when a script publishes a new name).
    /// </summary>
    internal sealed class ShaderGlobalsKeeper
    {
        private static readonly string[] Vectors =
        {
            "_Sc_AirCool", "_Sc_AirFar", "_Sc_AirLook", "_Sc_AirSky", "_Sc_AmbGround", "_Sc_AmbSky", "_Sc_BeastLook", "_Sc_BodyScan", "_Sc_BodyScanCol",
            "_Sc_BodyScanP", "_Sc_CabinLamps", "_Sc_CabinMax", "_Sc_CabinMin", "_Sc_CloudBand", "_Sc_CloudBandColor", "_Sc_CloudFrom", "_Sc_CloudLit",
            "_Sc_CloudLook", "_Sc_CloudShade", "_Sc_CloudShadow", "_Sc_CoatGround", "_Sc_CoatSky", "_Sc_DistSoft", "_Sc_DistSoftRange", "_Sc_DistSoftTexel", "_Sc_EntryShip",
            "_Sc_EntryBright", "_Sc_EntryCloud", "_Sc_EntryDrift", "_Sc_EntryShade",
            "_Sc_FarBend", "_Sc_FarCenter", "_Sc_FarMaskParams", "_Sc_FigureBox", "_Sc_FigureShade", "_Sc_FloraTint", "_Sc_Fog", "_Sc_FogHeight", "_Sc_FogSky", "_Sc_FogSun",
            "_Sc_FogSunDir", "_Sc_GasHi", "_Sc_GasLo", "_Sc_GasMid", "_Sc_GrassTint", "_Sc_IndirectLight", "_Sc_IndirectLight2", "_Sc_IndoorColor",
            "_Sc_LampBounce", "_Sc_LampBounceDir", "_Sc_LampColor", "_Sc_LampDir", "_Sc_LampPos", "_Sc_LampShape", "_Sc_LampVoxel", "_Sc_LandmarkClip",
            "_Sc_Light", "_Sc_Look", "_Sc_Look2", "_Sc_Look3", "_Sc_Look4", "_Sc_LookCoat", "_Sc_LookCrownMid", "_Sc_LookDay", "_Sc_LookEdge", "_Sc_LookEye",
            "_Sc_LookGlowHaze", "_Sc_LookGlowHaze2", "_Sc_LookGrass", "_Sc_LookGround", "_Sc_LookGrowth", "_Sc_LookIce", "_Sc_LookLeaf", "_Sc_LookMelt",
            "_Sc_LookMelt2", "_Sc_LookNear", "_Sc_LookPlant", "_Sc_LookSea", "_Sc_LookStyle", "_Sc_LookSunDir", "_Sc_LookSunHue", "_Sc_LookWater", "_Sc_LookWood",
            "_Sc_MistCam", "_Sc_MistColor", "_Sc_MistWisp", "_Sc_NightAir", "_Sc_NightLook", "_Sc_PushArea", "_Sc_RangeLook", "_Sc_RangeStyle", "_Sc_RoomMax",
            "_Sc_RoomMin", "_Sc_RoomProbe", "_Sc_ScanWave", "_Sc_ScanWaveCol", "_Sc_ScanWaveParams", "_Sc_Season", "_Sc_Sky", "_Sc_SkyZenith", "_Sc_StarBall",
            "_Sc_StarClock", "_Sc_StarForm", "_Sc_StarGlow", "_Sc_StarHue", "_Sc_StarSeen", "_Sc_SunDir", "_Sc_Surface", "_Sc_ThinGlow", "_Sc_Underwater",
            "_Sc_UnderwaterSky", "_Sc_VolDust", "_Sc_VolLamp", "_Sc_VolLampOwn", "_Sc_VolLight", "_Sc_VolMarch", "_Sc_VolTexel", "_Sc_WaterTint", "_Sc_Wind",
        };

        private static readonly string[] Floats =
        {
            "_Sc_Caustics", "_Sc_CozyLight", "_Sc_DarkFloor", "_Sc_FarAir", "_Sc_FarSeaWater", "_Sc_FlickerScale", "_Sc_FxLightCount", "_Sc_GlowPulse",
            "_Sc_Indoor", "_Sc_LookCabin", "_Sc_LookDebris", "_Sc_LookGem", "_Sc_LookGrassShadow", "_Sc_LookModel", "_Sc_MistFloor", "_Sc_ModelLight",
            "_Sc_PushCount", "_Sc_RLampCount", "_Sc_RangeSink", "_Sc_RoomFresh", "_Sc_SeaLevel", "_Sc_SpaceCalm", "_Sc_WaterMode", "_Sc_WindowGlow",
        };

        private static readonly int[] VectorIds = System.Array.ConvertAll(Vectors, Shader.PropertyToID);
        private static readonly int[] FloatIds = System.Array.ConvertAll(Floats, Shader.PropertyToID);

        private readonly Vector4[] _vectors = new Vector4[VectorIds.Length];
        private readonly float[] _floats = new float[FloatIds.Length];
        private readonly Camera _camera;
        private (bool On, FogMode Mode, Color Color, float Density, float Start, float End) _fog;
        private (AmbientMode Mode, Color Light, Light Sun) _ambient;
        private (CameraClearFlags Clear, Color Background, float Near, float Far) _lens;

        /// <param name="camera">The film's camera.</param>
        public ShaderGlobalsKeeper(Camera camera)
        {
            _camera = camera;
            for (int i = 0; i < VectorIds.Length; i++)
            {
                _vectors[i] = Shader.GetGlobalVector(VectorIds[i]);
            }

            for (int i = 0; i < FloatIds.Length; i++)
            {
                _floats[i] = Shader.GetGlobalFloat(FloatIds[i]);
            }

            _fog = (RenderSettings.fog, RenderSettings.fogMode, RenderSettings.fogColor, RenderSettings.fogDensity, RenderSettings.fogStartDistance, RenderSettings.fogEndDistance);
            _ambient = (RenderSettings.ambientMode, RenderSettings.ambientLight, RenderSettings.sun);
            _lens = (camera.clearFlags, camera.backgroundColor, camera.nearClipPlane, camera.farClipPlane);
        }

        /// <summary>Puts everything back. May be called more than once.</summary>
        public void Restore()
        {
            for (int i = 0; i < VectorIds.Length; i++)
            {
                Shader.SetGlobalVector(VectorIds[i], _vectors[i]);
            }

            for (int i = 0; i < FloatIds.Length; i++)
            {
                Shader.SetGlobalFloat(FloatIds[i], _floats[i]);
            }

            (RenderSettings.fog, RenderSettings.fogMode, RenderSettings.fogColor, RenderSettings.fogDensity, RenderSettings.fogStartDistance, RenderSettings.fogEndDistance) = _fog;
            (RenderSettings.ambientMode, RenderSettings.ambientLight, RenderSettings.sun) = _ambient;
            if (_camera != null)
            {
                (_camera.clearFlags, _camera.backgroundColor, _camera.nearClipPlane, _camera.farClipPlane) = _lens;
            }
        }
    }
}
