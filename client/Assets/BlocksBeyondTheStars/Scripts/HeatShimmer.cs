// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Heat-haze shimmer on hot worlds ("Welten reicher"): a camera-parented full-screen quad lays the
    /// scene with a faint, rising, depth-faded UV warp over the frame, so the far field boils in the heat. Atmosphere-gated like
    /// the auroras — only on worlds with real air (skip airless space-sky bodies + the NoAirTemperature sentinel)
    /// and only with the visor open to the sky. The <see cref="HeatHaze"/> shader does the distortion; here we
    /// size the quad to the frustum, drive the global <c>_HeatAmp</c> from the air temperature, and switch the
    /// quad off entirely when there is no heat so normal worlds pay nothing. URP only (the shader needs the
    /// opaque + depth textures); under Built-in RP the shader is a no-op and this just idles.
    /// </summary>
    public sealed class HeatShimmer : MonoBehaviour
    {
        public GameBootstrap Game;
        public Camera Camera;

        private const float HotWarmC = 38f;  // shimmer begins at/above this air temperature
        private const float HotMaxC = 75f;   // full strength at/above this
        private static readonly int HeatAmpId = Shader.PropertyToID("_HeatAmp");

        private Transform _quad;
        private float _amp; // smoothed 0..1 heat amount

        // Localized heat (e.g. standing beside a lavafall, L3): fed per-frame from LavaFallView and OR-ed into the
        // world-temperature shimmer, so even a cool world boils near molten lava. Decays if not refreshed.
        private static float _proximityHeat;
        public static void AddProximityHeat(float amp01) => _proximityHeat = Mathf.Max(_proximityHeat, Mathf.Clamp01(amp01));

        private void Start()
        {
            var shader = Shader.Find("BlocksBeyondTheStars/HeatHaze");
            if (shader == null)
            {
                enabled = false;
                return;
            }

            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "HeatHaze";
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                Destroy(col);
            }

            go.GetComponent<Renderer>().sharedMaterial = new Material(shader);
            _quad = go.transform;
            _quad.SetParent((Camera != null ? Camera.transform : transform), false);
            go.SetActive(false);
        }

        private bool _opaqueHeld; // #1520: our open opaque-texture request, released when the quad hides or we die

        private void OnDestroy()
        {
            ClientSettings.RequestOpaqueTexture(false, ref _opaqueHeld);
        }

        private void Update()
        {
            if (_quad == null)
            {
                return;
            }

            var cam = Camera;
            var env = Game != null ? Game.Environment : null;
            // Needs real air (not airless/space-sky, guard the −999 sentinel), open sky, genuinely hot — and the
            // depth + opaque textures (#2391): Potato/Low have neither, and the quad re-draws the whole frame from
            // them, so there it must stay off entirely (the shader discards as a second line of defence).
            bool screenFx = ClientSettings.ScreenSpaceFxAllowed;
            bool hotWorld = env != null && !env.SpaceSky && env.Temperature > HotWarmC;
            bool show = screenFx && hotWorld && cam != null && Game.ExposedToSky && !Game.SpaceViewActive;

            float target = 0f;
            if (show)
            {
                target = Mathf.Clamp01(Mathf.InverseLerp(HotWarmC, HotMaxC, env.Temperature));
            }

            // Localized lavafall heat OR-ed in (works even on a cool world / under cover, as long as we have a
            // camera and aren't in the space view). Decays each frame unless LavaFallView keeps refreshing it.
            if (_proximityHeat > 0f && cam != null && screenFx && !Game.SpaceViewActive)
            {
                target = Mathf.Max(target, _proximityHeat);
            }

            target *= env != null ? Mathf.InverseLerp(0.03f, 0.25f, env.AtmosphereDensity) : 1f; // it is the air that trembles: none, no shimmer

            _proximityHeat = Mathf.Max(0f, _proximityHeat - Time.deltaTime * 1.5f);

            _amp = Mathf.MoveTowards(_amp, target, Time.deltaTime * 0.5f); // shimmer eases in / out
            Shader.SetGlobalFloat(HeatAmpId, _amp);

            bool active = _amp > 0.005f;
            if (_quad.gameObject.activeSelf != active)
            {
                _quad.gameObject.SetActive(active);
                ClientSettings.RequestOpaqueTexture(active, ref _opaqueHeld); // #1520: the haze quad samples the opaque copy
            }

            if (!active)
            {
                return;
            }

            // Fit the quad to the camera frustum just past the near plane so it always covers the viewport.
            float z = Mathf.Max(cam.nearClipPlane + 0.05f, 0.2f);
            float h = 2f * z * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float w = h * cam.aspect;
            _quad.localPosition = new Vector3(0f, 0f, z);
            _quad.localRotation = Quaternion.identity;
            _quad.localScale = new Vector3(w * 1.05f, h * 1.05f, 1f); // slight overscan to hide edges
        }

        private void OnDisable()
        {
            Shader.SetGlobalFloat(HeatAmpId, 0f); // never leave the warp on when we stop driving it
        }
    }
}
