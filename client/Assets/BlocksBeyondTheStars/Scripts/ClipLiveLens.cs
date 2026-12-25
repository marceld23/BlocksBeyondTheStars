// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Holds the player's own camera at a capture pose (<c>-clipLiveView</c>), so the screen picture shows the world the way
    /// the game draws it: with the traced indirect light, which only the gameplay camera gets
    /// (<see cref="IndirectLight.RendererFor"/>), the preset's MSAA and the HDR working buffer — none of which reach the
    /// recorder's clone camera and its 8-bit target (<see cref="ClipFrameWriter"/>). It writes in <c>LateUpdate</c> after
    /// every gameplay writer, the prologue's rig (210) and the cutscene rig (211); once it is gone the
    /// <see cref="PlayerController"/> re-asserts the eye pose. The HUD steps aside meanwhile.
    /// </summary>
    [DefaultExecutionOrder(220)]
    public sealed class ClipLiveLens : MonoBehaviour
    {
        private const string Reason = "clip-live-view";

        private Camera _camera;
        private float _fieldOfView;
        private bool _posed;
        private Vector3 _position;
        private Quaternion _rotation;

        /// <summary>Takes <paramref name="camera"/>. <paramref name="freezeControls"/>: every overlay goes and the controls
        /// freeze like in a cutscene; without it only the HUD goes (a clip that walks or flies needs the controls).</summary>
        public static ClipLiveLens Take(Camera camera, float fieldOfView, bool freezeControls)
        {
            var lens = new GameObject("ClipLiveLens").AddComponent<ClipLiveLens>();
            lens._camera = camera;
            lens._fieldOfView = fieldOfView;
            GameBootstrap.Cutscenes.SetHud(Reason, true);
            GameBootstrap.Cutscenes.Set(Reason, freezeControls);
            return lens;
        }

        /// <summary>The pose for this frame and the ones after it; <paramref name="posed"/> false leaves the camera where the
        /// game has it.</summary>
        public void Hold(bool posed, Vector3 position, Quaternion rotation)
        {
            _posed = posed;
            _position = position;
            _rotation = rotation;
        }

        private void LateUpdate()
        {
            if (_camera == null)
            {
                return;
            }

            if (_posed)
            {
                _camera.transform.SetPositionAndRotation(_position, _rotation);
            }

            if (_fieldOfView > 0f)
            {
                _camera.fieldOfView = _fieldOfView;
            }
        }

        private void OnDestroy()
        {
            GameBootstrap.Cutscenes.SetHud(Reason, false);
            GameBootstrap.Cutscenes.End(Reason);
        }
    }
}
