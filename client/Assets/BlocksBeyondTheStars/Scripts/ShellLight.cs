// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The one light of the start screens (#4768): the menu's backdrop, the title and the first-start film. It is the flight view's light
    /// (<see cref="Sky.PublishSpaceLight"/>, <see cref="SpaceLook"/>, <see cref="StarLight"/>), said aloud for one camera: right before the
    /// camera draws it notes the globals it changes and sets its own, right after the camera it puts them back (the way of
    /// <see cref="LookPreviewLight"/>). So a menu looks the same before the first world and after the tenth, and neither a world nor an
    /// editor's preview sees anything of it. On a desktop from Medium up a sun light lets the hull throw its own shadows; it is on only
    /// while this camera draws, so no preview takes it for its own.
    /// </summary>
    public sealed class ShellLight : MonoBehaviour
    {
        private static readonly int LookId = Shader.PropertyToID("_Sc_Look");
        private static readonly int LightId = Shader.PropertyToID("_Sc_Light");
        private static readonly int SunDirId = Shader.PropertyToID("_Sc_SunDir");
        private static readonly int FogId = Shader.PropertyToID("_Sc_Fog");
        private static readonly int IndoorColorId = Shader.PropertyToID("_Sc_IndoorColor");
        private static readonly int ModelLightId = Shader.PropertyToID("_Sc_ModelLight");
        private static readonly int WindowGlowId = Shader.PropertyToID("_Sc_WindowGlow");

        /// <summary>What a world, its weather and its places leave behind and space does not have.</summary>
        private static readonly int[] NothingIds = Ids("_Sc_FloraTint", "_Sc_CloudShadow", "_Sc_MistWisp", "_Sc_MistColor", "_Sc_CloudBand", "_Sc_AirFar",
            "_Sc_AirSky", "_Sc_AirCool", "_Sc_AirLook", "_Sc_NightLook", "_Sc_NightAir", "_Sc_ThinGlow", "_Sc_DistSoft", "_Sc_DistSoftRange", "_Sc_RoomProbe", "_Sc_CabinMin",
            "_Sc_CabinMax", "_Sc_CabinLamps", "_Sc_LookMelt", "_Sc_LookMelt2");

        private static readonly int[] VectorIds = Ids("_Sc_Look", "_Sc_Look2", "_Sc_Look3", "_Sc_LookStyle", "_Sc_AmbSky", "_Sc_AmbGround", "_Sc_LookSunHue",
            "_Sc_LookSunDir", "_Sc_SkyZenith", "_Sc_LookDay", "_Sc_FogSun", "_Sc_LookGlowHaze", "_Sc_Sky", "_Sc_FogSky", "_Sc_Light", "_Sc_SunDir", "_Sc_Fog", "_Sc_IndoorColor");

        private static readonly int[] FloatIds = Ids("_Sc_LookModel", "_Sc_ModelLight", "_Sc_WindowGlow", "_Sc_Indoor");
        private static readonly int IndoorId = FloatIds[3];

        private readonly Vector4[] _vectors = new Vector4[VectorIds.Length], _nothing = new Vector4[NothingIds.Length];
        private readonly float[] _floats = new float[FloatIds.Length];
        private Camera _camera;
        private Transform _scene;
        private Color _star = Color.white;
        private Light _sun;
        private bool _saved;

        /// <summary>The way to the scene's star (world space).</summary>
        public Vector3 ToStar { get; set; } = Vector3.up;

        /// <summary>The ship the soft lights hang around, or null.</summary>
        public Transform Ship { get; set; }

        /// <summary>The share of the star's direct light that reaches the ship: 0 in a world's shadow.</summary>
        public float Sunlight { get; set; } = 1f;

        /// <summary>Lights what <paramref name="camera"/> draws of <paramref name="scene"/> from a star of the given colour. It goes with
        /// the camera and rests while the camera's object is switched off.</summary>
        public static ShellLight On(Camera camera, Transform scene, Vector3 toStar, Color star)
        {
            var light = camera.gameObject.AddComponent<ShellLight>();
            (light._camera, light._scene, light._star, light.ToStar) = (camera, scene, star, toStar.normalized);
            light.HangSun();
            StarLight.Take(star);
            return light;
        }

        private static int[] Ids(params string[] names) => System.Array.ConvertAll(names, Shader.PropertyToID);

        private void OnEnable()
        {
            if (_camera != null)
            {
                StarLight.Take(_star); // the film's star, or a flight's, was the last one
            }

            RenderPipelineManager.beginCameraRendering += OnBegin;
            RenderPipelineManager.endCameraRendering += OnEnd;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBegin;
            RenderPipelineManager.endCameraRendering -= OnEnd;
            Restore();
            SpaceLook.Leave();
            StarLight.CalmHulls(false);
        }

        /// <summary>The flight view's soft lights and calm hulls, and the effect lights where no <see cref="FxKit"/> hands them on.</summary>
        private void LateUpdate()
        {
            if (_camera == null)
            {
                return;
            }

            SpaceLook.Fly(_scene, Ship != null ? Ship.position : Vector3.zero, ToStar);
            StarLight.CalmHulls(true);
            if (FxKit.Instance == null)
            {
                FxLights.Upload(_camera.transform.position, Time.deltaTime);
            }
        }

        private void OnBegin(ScriptableRenderContext context, Camera camera)
        {
            if (camera != _camera || _camera == null)
            {
                return;
            }

            Save();
            foreach (int id in NothingIds)
            {
                Shader.SetGlobalVector(id, Vector4.zero);
            }

            Sky.PublishSpaceLight(ToStar);
            Vector4 look = Shader.GetGlobalVector(LookId);
            look.w *= Mathf.Clamp01(Sunlight);
            Shader.SetGlobalVector(LookId, look);
            Shader.SetGlobalColor(LightId, StarLight.Key);
            Shader.SetGlobalVector(SunDirId, ToStar);
            Shader.SetGlobalVector(FogId, new Vector4(0f, 1f, 0f, 0f));
            Shader.SetGlobalColor(IndoorColorId, Color.white);
            Shader.SetGlobalFloat(IndoorId, 0f);
            Shader.SetGlobalFloat(ModelLightId, 1f);
            Shader.SetGlobalFloat(WindowGlowId, SpaceLook.WindowGlow);
            ShineSun(true);
        }

        private void OnEnd(ScriptableRenderContext context, Camera camera)
        {
            if (camera == _camera)
            {
                Restore();
            }
        }

        private void Save()
        {
            for (int i = 0; i < VectorIds.Length; i++)
            {
                _vectors[i] = Shader.GetGlobalVector(VectorIds[i]);
            }

            for (int i = 0; i < NothingIds.Length; i++)
            {
                _nothing[i] = Shader.GetGlobalVector(NothingIds[i]);
            }

            for (int i = 0; i < FloatIds.Length; i++)
            {
                _floats[i] = Shader.GetGlobalFloat(FloatIds[i]);
            }

            _saved = true;
        }

        private void Restore()
        {
            ShineSun(false);
            if (!_saved)
            {
                return;
            }

            _saved = false;
            for (int i = 0; i < VectorIds.Length; i++)
            {
                Shader.SetGlobalVector(VectorIds[i], _vectors[i]);
            }

            for (int i = 0; i < NothingIds.Length; i++)
            {
                Shader.SetGlobalVector(NothingIds[i], _nothing[i]);
            }

            for (int i = 0; i < FloatIds.Length; i++)
            {
                Shader.SetGlobalFloat(FloatIds[i], _floats[i]);
            }
        }

        /// <summary>The block shaders take only the shadow from this light, the brightness comes from the globals above.</summary>
        private void HangSun()
        {
            if (GraphicsSettings.currentRenderPipeline == null)
            {
                return;
            }

            var go = new GameObject("ShellSun");
            go.transform.SetParent(transform, false);
            _sun = go.AddComponent<Light>();
            _sun.type = LightType.Directional;
            _sun.shadows = LightShadows.Soft;
            _sun.enabled = false;
        }

        private void ShineSun(bool on)
        {
            if (_sun == null)
            {
                return;
            }

            on &= HighDetails.DesktopClass && FxKit.Preset >= QualityPreset.Medium;
            if (on)
            {
                _sun.transform.rotation = Quaternion.LookRotation(-ToStar); // the camera turns, the star does not
                _sun.shadowStrength = GameLook.PlainShadowStrength;
                _sun.GetUniversalAdditionalLightData().softShadowQuality = FxKit.Preset >= QualityPreset.High ? SoftShadowQuality.High : SoftShadowQuality.UsePipelineSettings;
            }

            if (_sun.enabled != on)
            {
                _sun.enabled = on;
            }
        }
    }
}
