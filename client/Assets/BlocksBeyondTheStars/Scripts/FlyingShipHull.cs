// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Client.Feel;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Geometry;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// One ship that flies over a planet (#4794), the own one or another player's: its blocks, its closed doors, its engines, its pilot in an open
    /// cockpit and the dust it throws up near the ground. The root stands at the pose, which is the underside of the hull, and the
    /// blocks lie on it exactly as on a parked ship, so nothing jumps between the two. A curve leans the hull about its middle. It
    /// has no colliders.
    /// </summary>
    internal sealed class FlyingShipHull
    {
        /// <summary>Dust flies while the hull is nearer to the ground than this (blocks).</summary>
        private const float DustHeight = 20f;

        private const float GroundLookSeconds = 0.2f;
        private const float DustSeconds = 1f / 30f;

        private static readonly Color EngineBlue = new Color(0.6f, 0.82f, 1f); // as in space

        private readonly GameObject _root;
        private readonly Transform _lean;
        private readonly List<ParticleSystem> _plumes = new List<ParticleSystem>();
        private GameObject _blocks, _doors;
        private SpaceShipDesign _design;
        private int _hullRgb;
        private QualityPreset _preset;
        private Vector3 _centre;
        private bool _drawn = true;
        private Vector3 _lift;
        private Quaternion _sway = Quaternion.identity;
        private float _fullRate, _burning = -1f;
        private float _nextGround, _nextDust, _groundY = float.NaN;
        private Color _dust;

        internal FlyingShipHull(string name, Transform parent)
        {
            _root = new GameObject(name);
            _root.transform.SetParent(parent, false);
            _lean = new GameObject("Lean").transform;
            _lean.SetParent(_root.transform, false);
        }

        /// <summary>The pose: its forward is the nose, its height the underside.</summary>
        internal Transform Transform => _root != null ? _root.transform : null;

        /// <summary>The ship is there to be looked at; false until its design has come.</summary>
        internal bool Built => _blocks != null;

        /// <summary>The longest side (blocks).</summary>
        internal float Extent { get; private set; } = 12f;

        /// <summary>From the underside to the top (blocks).</summary>
        internal float Height { get; private set; } = 4f;

        internal float HalfWidth { get; private set; } = 4f;

        internal float HalfLength { get; private set; } = 6f;

        /// <summary>The pilot of an open cockpit, or null.</summary>
        internal OpenCockpitPilot Pilot => OpenCockpitPilot.On(_blocks);

        /// <summary>Builds the ship, or builds it again after its blocks, its paint or the graphics level changed. True when it did.
        /// </summary>
        internal bool Fit(GameBootstrap game, SpaceShipDesign design, int hullRgb)
        {
            if (!ShipMeshBuilder.HasDesign(design)
                || (_blocks != null && ReferenceEquals(design, _design) && hullRgb == _hullRgb && _preset == FxKit.Preset))
            {
                return false;
            }

            var blocks = ShipMeshBuilder.BuildVoxelShip(game, _lean, design, out float extent, Rgb(hullRgb));
            if (blocks == null)
            {
                return false; // the textures are not ready yet
            }

            ShipCinematicFx.DestroyWithMeshes(_blocks);
            _blocks = blocks;
            _design = design;
            _hullRgb = hullRgb;
            _preset = FxKit.Preset;
            Extent = extent;
            Measure(design);
            var cells = SpaceView.CellsFromDesign(design, out _centre);
            _blocks.transform.localPosition = new Vector3(_centre.x - (design.Width * 0.5f), _centre.y, _centre.z - (design.Length * 0.5f));
            _doors = ShipHatchDoor.BuildAll(_blocks.transform, game.Content, design, cells, _centre); // the doorways are air in the design
            ShipNavLights.Attach(_blocks.transform, cells, ShipMeshBuilder.ShapesOf(design), _centre, game.Content);
            OpenCockpitPilot.Attach(_blocks, game.Content, design);
            Engines(ShipMeshBuilder.ExhaustPoints(game.Content, design));
            Draw();
            return true;
        }

        /// <summary>Puts the ship at a pose. <paramref name="leanShare"/> is how much of the lean shows: in the open cockpit no more
        /// than the picture leans.</summary>
        internal void Place(Vector3 at, in AirPose pose, float leanShare = 1f)
        {
            var turn = Quaternion.Euler(pose.Pitch, pose.Yaw, -pose.Bank * leanShare);
            _root.transform.SetPositionAndRotation(at, turn);
            var up = Vector3.up * (Height * 0.5f);
            _lean.localPosition = (Quaternion.Inverse(turn) * (up + _lift)) - (_sway * up); // about the middle, not about the keel
            _lean.localRotation = _sway;
        }

        /// <summary>A small swing on top of the pose, from the next <see cref="Place"/> on until it is set again: the middle of the hull
        /// lifted by <paramref name="lift"/> (up in the world, blocks) and turned by <paramref name="turn"/> in the frame of the ship.
        /// Zero and identity end it. The root, and with it the pose, does not move.</summary>
        internal void Sway(Vector3 lift, Quaternion turn)
        {
            _lift = lift;
            _sway = turn;
        }

        internal void ShiftBy(Vector3 delta)
        {
            _root.transform.position += delta;
            _groundY = float.NaN;
        }

        /// <summary>Shows or hides the blocks. The lamps and the flames stay: they shine past the pilot's window too.</summary>
        internal void SetDrawn(bool drawn)
        {
            if (drawn != _drawn)
            {
                _drawn = drawn;
                Draw();
            }
        }

        /// <summary>Where the pilot of an open cockpit has his eyes; a swing of the hull (<see cref="Sway"/>) does not move them.</summary>
        internal Vector3 Eye(OpenCockpitPilot pilot)
        {
            var (x, y, z) = pilot.Seat.Eye;
            var up = Vector3.up * (Height * 0.5f);
            var fromMiddle = _blocks.transform.localPosition + new Vector3(x, y, z) - _centre - up;
            return _root.transform.position + up + (_root.transform.rotation * fromMiddle);
        }

        /// <summary>How hard the engines burn: 0 = out, 1 = full, more with the boost.</summary>
        internal void Burn(float power)
        {
            if (Mathf.Abs(power - _burning) < 0.03f && (power > 0f) == (_burning > 0f))
            {
                return;
            }

            _burning = power;
            foreach (var plume in _plumes)
            {
                if (plume != null)
                {
                    var emission = plume.emission;
                    emission.enabled = power > 0f;
                    emission.rateOverTime = _fullRate * power;
                }
            }
        }

        /// <summary>What the engines do at a speed, from the glow of a hovering ship to the full flame.</summary>
        internal static float PowerAt(float speedShare, bool boost)
            => (0.3f + (0.7f * Mathf.Clamp01(speedShare))) * (boost ? BoostLook.FlameEmission : 1f);

        /// <summary>The dust under a ship close to the ground, in the colour of that ground.</summary>
        internal void Dust(GameBootstrap game)
        {
            if (_blocks == null || FxKit.Preset == QualityPreset.Potato || game.WorldPaused || Time.time < _nextDust)
            {
                return;
            }

            _nextDust = Time.time + DustSeconds; // the same cloud at every frame rate
            var at = _root.transform.position;
            if (Time.time >= _nextGround)
            {
                _nextGround = Time.time + GroundLookSeconds;
                LookDown(game, at);
            }

            float over = at.y - _groundY;
            if (over < DustHeight) // no ground known: not a number, no dust
            {
                float strength = 1f - Mathf.Clamp01(over / DustHeight);
                ShipCinematicFx.DustSwirl(new Vector3(at.x, _groundY, at.z), 2f + (HalfWidth * 0.8f), strength * strength, _dust);
            }
        }

        internal void Destroy()
        {
            ShipCinematicFx.DestroyWithMeshes(_blocks);
            _blocks = null;
            if (_root != null)
            {
                Object.Destroy(_root);
            }

            _plumes.Clear();
        }

        private void LookDown(GameBootstrap game, Vector3 at)
        {
            _groundY = float.NaN;
            int x = Mathf.FloorToInt(at.x), y = Mathf.FloorToInt(at.y), z = Mathf.FloorToInt(at.z);
            for (int down = 0; down <= DustHeight; down++)
            {
                if (!game.World.GetBlock(x, y - down, z).IsAir)
                {
                    _groundY = y - down + 1;
                    _dust = ShipCinematicFx.GroundColor(game, new Vector3i(x, y - down, z));
                    return;
                }
            }
        }

        private void Measure(SpaceShipDesign design)
        {
            int top = 0;
            foreach (int y in design.Y)
            {
                top = Mathf.Max(top, y + 1);
            }

            Height = Mathf.Max(1, top);
            HalfWidth = Mathf.Max(1, design.Width) * 0.5f;
            HalfLength = Mathf.Max(1, design.Length) * 0.5f;
        }

        private void Engines(List<(Vector3 Local, float Size)> exhausts)
        {
            _plumes.Clear(); // the old ones went with the old blocks
            bool light = !HighDetails.DesktopClass, weakest = _preset == QualityPreset.Potato && !light;
            _fullRate = weakest ? 10f : 45f * Mathf.Max(0.4f, FxKit.Density) * (light || _preset == QualityPreset.Low ? 0.5f : 1f);
            foreach (var (local, size) in exhausts)
            {
                var plume = SpaceFx.EnginePlume(_blocks.transform, local, size, EngineBlue);
                if (plume == null)
                {
                    continue;
                }

                if (weakest)
                {
                    // Only a glow at the nozzle: few big soft spots that hardly move.
                    var main = plume.main;
                    main.startSpeed = 0.4f * size;
                    main.startSize = new ParticleSystem.MinMaxCurve(0.6f * size, 0.9f * size);
                }

                _plumes.Add(plume);
            }

            _burning = -1f;
        }

        private void Draw()
        {
            if (_blocks == null)
            {
                return;
            }

            if (_doors != null)
            {
                _doors.SetActive(_drawn);
            }

            // Only the blocks themselves: what hangs deeper is the pilot, and the lamps are glow cards.
            foreach (var part in _blocks.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (part.transform.parent == _blocks.transform && !ShipNavLights.IsGlowCard(part))
                {
                    part.forceRenderingOff = !_drawn;
                }
            }
        }

        internal static Color Rgb(int rgb) => new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);
    }
}
