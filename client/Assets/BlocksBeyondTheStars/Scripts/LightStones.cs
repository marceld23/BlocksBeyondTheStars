// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.Aquaris;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The light stones of one player (#4929) while they shine: one warm effect light round the player — no beam, and like every effect light
    /// it shines through walls — and the stones. Everybody else, and the player in third person, sees them circle the figure; in first
    /// person they hang quietly at the lower left of the view. Where and when: <see cref="LightStoneOrbit"/>.
    /// The component sits on the figure. The own player's reads the lamp key's state from <see cref="PlayerController"/>; for everybody
    /// else <see cref="RemotePlayers"/> says it (<see cref="Show"/>).
    /// </summary>
    public sealed class LightStones : MonoBehaviour
    {
        private const float StoneGlow = 1.1f;
        private static readonly Color WarmWhite = new Color(1f, 0.80f, 0.74f);

        private PlayerController _own;
        private GameBootstrap _game;
        private BlocksBeyondTheStars.Shared.Definitions.HeldFloatProperties _shape;
        private Transform _group;
        private Transform[] _stones;
        private Mesh _mesh;
        private Material _material;
        private int _light;
        private bool _lit;

        /// <summary>The own player's stones, on the figure of <paramref name="player"/>.</summary>
        public static void AttachOwn(PlayerController player)
            => player.Avatar.gameObject.AddComponent<LightStones>()._own = player;

        /// <summary>Whether the lamp key lights stones and no beam for this player.</summary>
        public static bool InPlaceOfABeam(GameBootstrap game)
            => game != null && LightStoneOrbit.InPlaceOfABeam(game.Equipment, game.Content);

        /// <summary>Lights or darkens the stones of another player's figure. They are made the first time they shine.</summary>
        public static void Show(GameObject figure, GameBootstrap game, bool lit)
        {
            if (figure == null || !(figure.TryGetComponent<LightStones>(out var stones) || lit))
            {
                return;
            }

            if (stones == null)
            {
                stones = figure.AddComponent<LightStones>();
            }

            stones._game = game;
            stones._lit = lit;
        }

        private void LateUpdate()
        {
            Transform eye = null;
            Camera view = null;
            if (_own != null)
            {
                _game = _own.Game;
                _lit = _own.LampOn && InPlaceOfABeam(_game) && !_game.Airborne && !_game.CinematicCameraActive && !_game.SpaceViewActive;
                view = _own.Camera;
                eye = view != null && !_own.ThirdPerson ? view.transform : null;
            }

            Light(_lit);
            if (!_lit)
            {
                if (_group != null)
                {
                    _group.gameObject.SetActive(false);
                }

                return;
            }

            if (_group == null)
            {
                Make();
            }

            // A figure that is not drawn (the seat of a vehicle) has no stones round it either, only the light.
            _group.gameObject.SetActive(eye != null || _own == null || _own.Avatar.IsVisible);
            Place(eye, view);
        }

        private void Place(Transform eye, Camera view)
        {
            bool calm = FxKit.ReducedEffects;
            double now = Time.timeAsDouble;
            var on = eye != null ? eye : transform;
            if (_group.parent != on)
            {
                _group.SetParent(on, false);
            }

            float high = view != null ? Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad) : 1f;
            for (int i = 0; i < _stones.Length; i++)
            {
                _stones[i].localPosition = GlyphStones.ToUnity(eye != null
                    ? LightStoneOrbit.InView(_shape, i, now, high * view.aspect, high, calm)
                    : LightStoneOrbit.Around(_shape, i, now, calm));
                _stones[i].localRotation = GlyphStones.ToUnity(LightStoneOrbit.Turn(i, now, calm || eye != null));
                _stones[i].localScale = Vector3.one * (eye != null ? LightStoneOrbit.ViewScale : 1f);
            }
        }

        private void Make()
        {
            _shape = LightStoneOrbit.ShapeOf(_game != null ? _game.Content : null);
            _group = new GameObject("LightStones").transform;
            _material = GlyphStones.NewMaterial(StoneGlow);
            var stone = new StoneMesh();
            stone.AddStone(default, new System.Numerics.Vector3(_shape.Size), System.Numerics.Quaternion.Identity, GlyphStones.Cut, 3);
            _mesh = GlyphStones.ToMesh(stone, "LightStone");
            _stones = new Transform[_shape.Stones];
            for (int i = 0; i < _stones.Length; i++)
            {
                var part = GlyphStones.Part("LightStone", _group, _mesh, _material);
                part.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // a light throws no shadow of itself
                _stones[i] = part.transform;
            }
        }

        private void Light(bool on)
        {
            bool there = _light != 0 && FxLights.Has(_light);
            if (on && !there)
            {
                _light = FxLights.Attach(transform, Vector3.up * LightStoneOrbit.LightHeight, WarmWhite, LightStoneOrbit.LightIntensity, LightStoneOrbit.LightRadius);
            }
            else if (!on && there)
            {
                FxLights.Remove(_light);
                _light = 0;
            }
        }

        private void OnDisable()
        {
            Light(false);
            if (_group != null)
            {
                _group.gameObject.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            if (_group != null)
            {
                Destroy(_group.gameObject); // in first person it hangs on the camera
            }

            Destroy(_mesh);
            Destroy(_material);
        }
    }
}
