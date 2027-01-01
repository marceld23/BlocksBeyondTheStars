// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// #4919: the rocket hang glider seen by the one who flies it: the sail's front edge at the top of the picture, the control
    /// bar across the lower third and the left hand on it; the held item stays on the right. It comes in and goes within
    /// <see cref="Seconds"/> and shows wherever the viewmodel's hands do — not in third person, in films, in capture runs or in
    /// space. Five small meshes without shadows, on every preset. Sits on the camera, made the first time the wing opens.
    /// </summary>
    internal sealed class FirstPersonWing : MonoBehaviour
    {
        private const float Seconds = 0.3f;

        /// <summary>How far the edge comes down from above and the bar up from below while the wing opens (metres).</summary>
        private const float Travel = 0.34f;

        private PlayerController _player;
        private Viewmodel _hands;
        private Transform _edge, _sail, _bar, _hand;
        private Material _sailMat, _frameMat;
        private float _open;

        /// <summary>The wing's view for <paramref name="player"/>, made when it is first needed.</summary>
        public static FirstPersonWing For(PlayerController player)
        {
            var hands = player.View;
            if (hands == null)
            {
                return null;
            }

            var wing = hands.gameObject.AddComponent<FirstPersonWing>();
            wing._player = player;
            wing._hands = hands;
            (wing._sailMat, wing._frameMat) = PlayerAvatar.WingMaterials();
            wing._edge = wing.Part("WingEdge", wing._frameMat);
            wing._sail = wing.Part("WingSail", wing._sailMat);
            wing._bar = wing.Part("WingBar", wing._frameMat);
            return wing;
        }

        private Transform Part(string partName, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = partName;
            Destroy(go.GetComponent<Collider>()); // a picture only: it must not stop the body it hangs on
            go.transform.SetParent(transform, false);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            go.SetActive(false);
            return go.transform;
        }

        private void LateUpdate()
        {
            bool flying = _player != null && _player.Gliding && _player.FliesRocketGlider;
            if (!_hands.HandsShown)
            {
                _open = flying ? 1f : 0f; // back in first person it is simply there
                Show(false, false);
                return;
            }

            _open = Mathf.MoveTowards(_open, flying ? 1f : 0f, Time.deltaTime / Seconds);
            bool hand = _open > 0f && _hands.LeftHandFree;
            Show(_open > 0f, hand);
            if (_open <= 0f)
            {
                return;
            }

            float away = Travel * (1f - Mathf.SmoothStep(0f, 1f, _open));
            float sway = UiKit.ReducedMotion ? 0f : Mathf.Sin(Time.time * 1.7f) * 0.006f;
            var edge = RocketWingPose.ViewEdge;
            var bar = RocketWingPose.ViewBar;
            _hands.PlaceInView(_edge, new Vector3(0f, edge.Y + away + sway, edge.Z), new Vector3(3.2f, 0.022f, 0.022f));
            _hands.PlaceInView(_sail, new Vector3(0f, edge.Y + 0.03f + away + sway, edge.Z - 0.2f), new Vector3(3.2f, 0.012f, 0.40f));
            _hands.PlaceInView(_bar, new Vector3(0f, bar.Y - away - sway, bar.Z), new Vector3(2.6f, 0.026f, 0.026f));
            if (hand)
            {
                PlaceHand(new Vector3(RocketWingPose.ViewGripX, bar.Y - away - sway, bar.Z));
            }
        }

        /// <summary>The fist closes round the bar at <paramref name="grip"/>; the forearm comes up to it from below and outside.</summary>
        private void PlaceHand(Vector3 grip)
        {
            var turn = Quaternion.Euler(RocketWingPose.ViewArmPitch, RocketWingPose.ViewArmYaw, 0f);
            _hands.PlaceInView(_hand, grip, Vector3.one * Viewmodel.HandScale);
            _hand.localRotation = turn;
            var fist = ClimbHandPose.FistAt;
            _hand.localPosition -= turn * (new Vector3(fist.X, fist.Y, fist.Z) * _hand.localScale.x);
        }

        private void Show(bool wing, bool hand)
        {
            if (hand && _hand == null)
            {
                _hand = _hands.BuildBarHand();
            }
            else if (!wing && _hand != null)
            {
                Destroy(_hand.gameObject); // made anew for the next glide, in the sleeve of that moment
                _hand = null;
            }

            if (_edge.gameObject.activeSelf != wing)
            {
                _edge.gameObject.SetActive(wing);
                _sail.gameObject.SetActive(wing);
                _bar.gameObject.SetActive(wing);
            }

            if (_hand != null && _hand.gameObject.activeSelf != hand)
            {
                _hand.gameObject.SetActive(hand);
            }
        }

        private void OnDestroy()
        {
            Destroy(_sailMat);
            Destroy(_frameMat);
        }
    }
}
